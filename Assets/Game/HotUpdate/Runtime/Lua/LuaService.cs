using System;
using System.Threading;
using System.Threading.Tasks;
using XLua;

namespace Game.HotUpdate
{
    /// <summary>
    /// 管理唯一 LuaEnv、同步模块 Loader 和 Main 生命周期；不负责 Addressables 加载。
    /// </summary>
    public sealed class LuaService : ILuaService
    {
        private readonly IHotUpdateDiagnostics diagnostics;
        private readonly IAssetService assetService;
        private readonly LuaModuleNameResolver moduleNameResolver = new LuaModuleNameResolver();
        private readonly object lifecycleSync = new object();

        private LuaEnv luaEnv;
        private LuaModuleLoader moduleLoader;
        private LuaEntryLifecycle entryLifecycle;
        private LuaAssetBridge assetBridge;
        private string entryModuleName = string.Empty;
        private bool updateFaulted;

        public LuaService(IAssetService assetService, IHotUpdateDiagnostics diagnostics)
        {
            this.assetService = assetService ?? throw new ArgumentNullException(nameof(assetService));
            this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        public string Name => nameof(LuaService);
        public bool IsRunning { get; private set; }

        public Task<HotUpdateResult> StartAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            lock (lifecycleSync)
            {
                if (IsRunning)
                {
                    return Task.FromResult(HotUpdateResult.Succeeded(
                        $"Lua runtime is already running: {entryModuleName}."));
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    return Task.FromResult(HotUpdateResult.Failed(
                        HotUpdateErrorCode.Cancelled,
                        "Lua start was cancelled before it began."));
                }

                if (context?.LuaPackageCache == null || context.LuaPackageCache.IsDisposed)
                {
                    return Task.FromResult(HotUpdateResult.Failed(
                        HotUpdateErrorCode.LuaStartFailed,
                        "A valid LuaPackageCache is required before starting Lua."));
                }

                string requestedEntry = moduleNameResolver.NormalizeRequestedModule(
                    context.ActiveManifest?.EntryModule ?? context.Config?.EntryModule);
                if (string.IsNullOrEmpty(requestedEntry) ||
                    !context.LuaPackageCache.Modules.ContainsKey(requestedEntry))
                {
                    return Task.FromResult(HotUpdateResult.Failed(
                        HotUpdateErrorCode.LuaStartFailed,
                        $"Lua entry module '{requestedEntry}' is not available in the package cache."));
                }

                return Task.FromResult(StartInternal(context.LuaPackageCache, requestedEntry, cancellationToken));
            }
        }

        public void Tick(float deltaTime)
        {
            lock (lifecycleSync)
            {
                if (!IsRunning || updateFaulted)
                {
                    return;
                }

                try
                {
                    entryLifecycle?.Update(deltaTime);
                    // Tick 处理 xLua 延迟释放队列，应在主线程每帧调用。
                    luaEnv?.Tick();
                }
                catch (Exception exception)
                {
                    updateFaulted = true;
                    diagnostics.LogError(
                        HotUpdateErrorCode.LuaRuntimeFailed,
                        "Lua Update failed; further Lua Update calls are disabled.",
                        new LuaRuntimeException("Update", entryModuleName, exception));
                }
            }
        }

        public void Shutdown()
        {
            lock (lifecycleSync)
            {
                if (luaEnv == null && entryLifecycle == null)
                {
                    IsRunning = false;
                    return;
                }

                IsRunning = false;
                try
                {
                    entryLifecycle?.Shutdown();
                }
                catch (Exception exception)
                {
                    diagnostics.LogError(
                        HotUpdateErrorCode.LuaRuntimeFailed,
                        "Lua Shutdown failed.",
                        new LuaRuntimeException("Shutdown", entryModuleName, exception));
                }
                finally
                {
                    DisposeRuntime();
                }
            }
        }

        private HotUpdateResult StartInternal(
            LuaPackageCache packageCache,
            string requestedEntry,
            CancellationToken cancellationToken)
        {
            LuaEnv localEnv = null;
            LuaTable localEntryTable = null;
            LuaEntryLifecycle localLifecycle = null;
            LuaAssetBridge localAssetBridge = null;
            try
            {
                localEnv = new LuaEnv();
                LuaModuleLoader localLoader = new LuaModuleLoader(packageCache, moduleNameResolver, diagnostics);
                localEnv.AddLoader(localLoader.Load);

                // Lua 只看到非泛型桥接对象，不直接接触 IAssetService、Task 或 Addressables Handle。
                localAssetBridge = new LuaAssetBridge(assetService, diagnostics);
                localEnv.Global.Set("Assets", localAssetBridge);

                // requestedEntry 已由模块解析器和缓存校验，只包含合法模块片段。
                object[] values = localEnv.DoString(
                    $"return require('{requestedEntry}')",
                    $"HotUpdate.{requestedEntry}");
                if (values == null || values.Length == 0 || !(values[0] is LuaTable table))
                {
                    throw new InvalidOperationException(
                        $"Lua entry module '{requestedEntry}' must return a lifecycle table.");
                }

                localEntryTable = table;
                localLifecycle = new LuaEntryLifecycle(localEntryTable);
                localEntryTable = null; // ownership transferred to LuaEntryLifecycle
                localLifecycle.Start();

                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException("Lua entry started after cancellation was requested.");
                }

                luaEnv = localEnv;
                moduleLoader = localLoader;
                entryLifecycle = localLifecycle;
                assetBridge = localAssetBridge;
                entryModuleName = requestedEntry;
                updateFaulted = false;
                IsRunning = true;

                localEnv = null;
                localLifecycle = null;
                localAssetBridge = null;
                return HotUpdateResult.Succeeded($"Lua runtime started successfully: {requestedEntry}.");
            }
            catch (OperationCanceledException exception)
            {
                DisposeLocalRuntime(localLifecycle, localEntryTable, localAssetBridge, localEnv);
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    exception.Message,
                    exception);
            }
            catch (Exception exception)
            {
                DisposeLocalRuntime(localLifecycle, localEntryTable, localAssetBridge, localEnv);
                LuaRuntimeException runtimeException = exception as LuaRuntimeException ??
                    new LuaRuntimeException("Start", requestedEntry, exception);
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.LuaStartFailed,
                    runtimeException.Message,
                    runtimeException);
            }
        }

        private void DisposeRuntime()
        {
            // Main.Shutdown 已执行；此时释放桥接回调和资源，随后才能销毁 LuaEnv。
            try
            {
                assetBridge?.Dispose();
            }
            catch (Exception exception)
            {
                diagnostics.LogError(
                    HotUpdateErrorCode.LuaRuntimeFailed,
                    "Lua asset bridge disposal failed.",
                    exception);
            }
            finally
            {
                assetBridge = null;
            }

            // LuaFunction/LuaTable 必须先于 LuaEnv 释放，否则 xLua 仍持有 Lua 引用。
            try
            {
                entryLifecycle?.Dispose();
            }
            catch (Exception exception)
            {
                diagnostics.LogError(
                    HotUpdateErrorCode.LuaRuntimeFailed,
                    "Lua lifecycle reference disposal failed.",
                    new LuaRuntimeException("DisposeLifecycle", entryModuleName, exception));
            }
            finally
            {
                entryLifecycle = null;
            }

            moduleLoader = null;

            if (luaEnv != null)
            {
                try
                {
                    luaEnv.Dispose();
                }
                catch (Exception exception)
                {
                    diagnostics.LogError(
                        HotUpdateErrorCode.LuaRuntimeFailed,
                        "LuaEnv.Dispose failed.",
                        new LuaRuntimeException("Dispose", entryModuleName, exception));
                }
                finally
                {
                    luaEnv = null;
                }
            }

            entryModuleName = string.Empty;
            updateFaulted = false;
        }

        private void DisposeLocalRuntime(
            LuaEntryLifecycle lifecycle,
            LuaTable entryTable,
            LuaAssetBridge localAssetBridge,
            LuaEnv environment)
        {
            try
            {
                // Start 可能已经部分执行，尽力调用 Shutdown，但不能覆盖原始启动异常。
                lifecycle?.Shutdown();
            }
            catch (Exception exception)
            {
                diagnostics.LogWarning($"Lua cleanup Shutdown failed: {exception.Message}");
            }

            try
            {
                localAssetBridge?.Dispose();
                lifecycle?.Dispose();
                entryTable?.Dispose();
            }
            catch (Exception exception)
            {
                diagnostics.LogWarning($"Lua cleanup reference disposal failed: {exception.Message}");
            }

            try
            {
                environment?.Dispose();
            }
            catch (Exception exception)
            {
                diagnostics.LogWarning($"Lua cleanup LuaEnv.Dispose failed: {exception.Message}");
            }
        }
    }
}
