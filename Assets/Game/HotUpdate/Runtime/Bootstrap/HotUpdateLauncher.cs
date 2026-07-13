using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    public sealed class HotUpdateLauncher : MonoBehaviour
    {
        [SerializeField] private bool runOnStart = true;
        [SerializeField] private EnvironmentProfileCollection environmentProfiles = new EnvironmentProfileCollection();

        private CancellationTokenSource cancellationSource;
        private IHotUpdateDiagnostics diagnostics;
        private IAddressablesService addressablesService;
        private ICatalogUpdateService catalogUpdateService;
        private IContentDownloadService contentDownloadService;
        private IAssetService assetService;
        private ILuaPackageService luaPackageService;
        private ILuaService luaService;
        private LuaRuntimeDriver luaRuntimeDriver;
        private Task<HotUpdateResult> currentRunTask;

        public HotUpdateBootstrap Bootstrap { get; private set; }
        public HotUpdateContext Context { get; private set; }
        public IAssetService AssetService => assetService;

        public event Action<HotUpdateStage> StageChanged;
        public event Action<HotUpdateProgress> ProgressChanged;
        public event Action<HotUpdateResult> Failed;
        public event Action<ContentDownloadPlan> ConfirmationRequired;

        private async void Start()
        {
            if (runOnStart)
            {
                await RunAsync();
            }
        }

        public Task<HotUpdateResult> RunAsync()
        {
            if (currentRunTask != null && !currentRunTask.IsCompleted)
            {
                return currentRunTask;
            }

            // 重试前解除上一轮状态对象的事件，避免重复订阅并释放 CancellationTokenSource。
            if (Bootstrap != null)
            {
                Bootstrap.StageChanged -= OnStageChanged;
            }
            if (Context != null)
            {
                Context.ProgressChanged -= OnProgressChanged;
            }
            cancellationSource?.Dispose();
            cancellationSource = null;

            if (luaService?.IsRunning == true)
            {
                return Task.FromResult(HotUpdateResult.Succeeded("Hot update runtime is already running."));
            }

            cancellationSource?.Cancel();
            cancellationSource?.Dispose();
            cancellationSource = new CancellationTokenSource();

            diagnostics ??= new HotUpdateDiagnostics();
            // Launcher 生命周期内复用同一实例，重复 RunAsync 不会重复初始化 Addressables。
            addressablesService ??= new AddressablesService();
            catalogUpdateService ??= new CatalogUpdateService(addressablesService);
            if (contentDownloadService == null)
            {
                contentDownloadService = new ContentDownloadService(addressablesService);
                contentDownloadService.ConfirmationRequired += OnConfirmationRequired;
            }
            luaPackageService ??= new LuaPackageService(addressablesService);
            assetService ??= new AssetService(addressablesService, diagnostics);
            luaService ??= new LuaService(assetService, diagnostics);
            luaRuntimeDriver = GetComponent<LuaRuntimeDriver>();
            if (luaRuntimeDriver == null)
            {
                luaRuntimeDriver = gameObject.AddComponent<LuaRuntimeDriver>();
            }
            luaRuntimeDriver.Bind(luaService);
            EnvironmentService environmentService = new EnvironmentService(environmentProfiles);

            Bootstrap = new HotUpdateBootstrap(
                environmentService,
                new VersionService(),
                addressablesService,
                catalogUpdateService,
                contentDownloadService,
                assetService,
                luaPackageService,
                luaService,
                diagnostics);
            Bootstrap.StageChanged += OnStageChanged;

            // 配置由 Initialize 阶段解析后写入 Context，此处有意传入 null。
            Context = new HotUpdateContext(null, cancellationSource.Token);
            Context.ProgressChanged += OnProgressChanged;
            currentRunTask = RunAndPublishResultAsync(Bootstrap, Context, cancellationSource.Token);
            return currentRunTask;
        }

        public bool ResolveDownloadConfirmation(bool confirmed)
        {
            return contentDownloadService?.ResolveConfirmation(confirmed) == true;
        }

        private async Task<HotUpdateResult> RunAndPublishResultAsync(
            HotUpdateBootstrap bootstrap,
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult result = await bootstrap.RunAsync(context, cancellationToken);
            if (!result.IsSuccess)
            {
                InvokeSafely(Failed, result, nameof(Failed));
            }

            return result;
        }

        private void OnStageChanged(HotUpdateStage stage)
        {
            InvokeSafely(StageChanged, stage, nameof(StageChanged));
        }

        private void OnProgressChanged(HotUpdateProgress progress)
        {
            InvokeSafely(ProgressChanged, progress, nameof(ProgressChanged));
        }

        private void OnConfirmationRequired(ContentDownloadPlan plan)
        {
            InvokeSafely(ConfirmationRequired, plan, nameof(ConfirmationRequired));
        }

        private void InvokeSafely<T>(Action<T> handlers, T value, string eventName)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(value);
                }
                catch (Exception exception)
                {
                    // UI 订阅者异常不能中断热更新状态机。
                    diagnostics?.LogWarning($"Hot update event '{eventName}' handler failed: {exception.Message}");
                }
            }
        }

        private void OnDestroy()
        {
            cancellationSource?.Cancel();
            cancellationSource?.Dispose();
            cancellationSource = null;
            if (contentDownloadService != null)
            {
                contentDownloadService.ConfirmationRequired -= OnConfirmationRequired;
            }
            if (Bootstrap != null)
            {
                Bootstrap.StageChanged -= OnStageChanged;
            }
            if (Context != null)
            {
                Context.ProgressChanged -= OnProgressChanged;
            }
            luaRuntimeDriver?.Unbind();
            luaService?.Shutdown();
            // LuaEnv 必须先关闭，再释放其脚本缓存和 Addressables 句柄。
            luaPackageService?.Release();
            assetService?.ReleaseAll();
        }
    }
}
