using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class HotUpdateBootstrap
    {
        private readonly IEnvironmentService environmentService;
        private readonly IVersionService versionService;
        private readonly IAddressablesService addressablesService;
        private readonly ICatalogUpdateService catalogUpdateService;
        private readonly IContentDownloadService downloadService;
        private readonly IAssetService assetService;
        private readonly ILuaPackageService luaPackageService;
        private readonly ILuaService luaService;
        private readonly IHotUpdateDiagnostics diagnostics;
        private HotUpdateContext activeContext;

        public HotUpdateBootstrap(
            IEnvironmentService environmentService,
            IVersionService versionService,
            IAddressablesService addressablesService,
            ICatalogUpdateService catalogUpdateService,
            IContentDownloadService downloadService,
            IAssetService assetService,
            ILuaPackageService luaPackageService,
            ILuaService luaService,
            IHotUpdateDiagnostics diagnostics)
        {
            this.environmentService = environmentService;
            this.versionService = versionService;
            this.addressablesService = addressablesService;
            this.catalogUpdateService = catalogUpdateService;
            this.downloadService = downloadService;
            this.assetService = assetService;
            this.luaPackageService = luaPackageService;
            this.luaService = luaService;
            this.diagnostics = diagnostics;
        }

        public HotUpdateStage Stage { get; private set; } = HotUpdateStage.Idle;
        public event Action<HotUpdateStage> StageChanged;

        public async Task<HotUpdateResult> RunAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            if (context == null)
            {
                return Fail(HotUpdateErrorCode.InvalidConfiguration, "HotUpdateContext is null.");
            }

            try
            {
                activeContext = context;
                diagnostics.LogStage(HotUpdateStage.Idle);

                HotUpdateResult result = await RunStageAsync(
                    HotUpdateStage.Initialize,
                    () => InitializeServicesAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.LoadBuiltinManifest,
                    () => versionService.LoadBuiltinManifestAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.FetchRemoteManifest,
                    () => versionService.FetchRemoteManifestAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.CheckCompatibility,
                    () => versionService.CheckCompatibilityAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.InitializeAddressables,
                    () => addressablesService.InitializeAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.CheckCatalog,
                    () => catalogUpdateService.CheckForUpdatesAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.UpdateCatalog,
                    () => catalogUpdateService.UpdateCatalogsAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.CalculateDownload,
                    () => downloadService.CalculateDownloadSizeAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.DownloadContent,
                    () => downloadService.DownloadContentAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.PrepareLua,
                    () => luaPackageService.PrepareAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                result = await RunStageAsync(HotUpdateStage.StartLua,
                    () => luaService.StartAsync(context, cancellationToken));
                if (!result.IsSuccess) return EnterFailed(result);

                // 只有 Lua 入口成功后才提交稳定 Manifest，确保离线回退目标确实可启动。
                HotUpdateResult cacheResult = await versionService.CommitStableManifestAsync(context, cancellationToken);
                if (cacheResult.IsSuccess)
                {
                    diagnostics.LogInfo(cacheResult.Message);
                }
                else
                {
                    // 缓存写入失败不影响本次已完成的启动，但必须留下诊断信息。
                    diagnostics.LogWarning(cacheResult.Message);
                }

                SetStage(HotUpdateStage.Running);
                return HotUpdateResult.Succeeded("Hot update Stub flow reached Running.");
            }
            catch (OperationCanceledException exception)
            {
                return EnterFailed(HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Hot update flow was cancelled.", exception));
            }
            catch (Exception exception)
            {
                return EnterFailed(HotUpdateResult.Failed(HotUpdateErrorCode.Unknown, "Unhandled hot update exception.", exception));
            }
        }

        private async Task<HotUpdateResult> InitializeServicesAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult result = await environmentService.InitializeAsync(cancellationToken);
            if (!result.IsSuccess)
            {
                return result;
            }

            if (!string.IsNullOrEmpty(result.Message))
            {
                diagnostics.LogInfo(result.Message);
            }

            // Profile 解析和验证完成前，Context 不向其他服务暴露配置。
            context.Config = environmentService.Config;
            return await assetService.InitializeAsync(context, cancellationToken);
        }

        private async Task<HotUpdateResult> RunStageAsync(
            HotUpdateStage stage,
            Func<Task<HotUpdateResult>> operation)
        {
            SetStage(stage);
            HotUpdateResult result = await operation();
            if (!string.IsNullOrEmpty(result.Message))
            {
                diagnostics.LogInfo(result.Message);
            }

            return result;
        }

        private void SetStage(HotUpdateStage stage)
        {
            Stage = stage;
            if (activeContext != null)
            {
                activeContext.Progress.Stage = stage;
            }

            diagnostics.LogStage(stage);
            StageChanged?.Invoke(stage);
        }

        private HotUpdateResult EnterFailed(HotUpdateResult result)
        {
            Stage = HotUpdateStage.Failed;
            if (activeContext != null)
            {
                activeContext.Progress.Stage = Stage;
            }

            diagnostics.LogStage(Stage);
            diagnostics.LogError(result.ErrorCode, result.Message, result.Exception);
            StageChanged?.Invoke(Stage);
            return result;
        }

        private HotUpdateResult Fail(HotUpdateErrorCode errorCode, string message)
        {
            return EnterFailed(HotUpdateResult.Failed(errorCode, message));
        }
    }
}
