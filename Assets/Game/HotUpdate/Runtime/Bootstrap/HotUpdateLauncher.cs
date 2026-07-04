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
            contentDownloadService ??= new ContentDownloadService(addressablesService);
            luaPackageService ??= new LuaPackageService(addressablesService);
            assetService ??= new AssetService(addressablesService, diagnostics);
            luaService ??= new LuaService(diagnostics);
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

            // 配置由 Initialize 阶段解析后写入 Context，此处有意传入 null。
            Context = new HotUpdateContext(null, cancellationSource.Token);
            currentRunTask = Bootstrap.RunAsync(Context, cancellationSource.Token);
            return currentRunTask;
        }

        private void OnDestroy()
        {
            cancellationSource?.Cancel();
            cancellationSource?.Dispose();
            cancellationSource = null;
            luaRuntimeDriver?.Unbind();
            luaService?.Shutdown();
            // LuaEnv 必须先关闭，再释放其脚本缓存和 Addressables 句柄。
            luaPackageService?.Release();
            assetService?.ReleaseAll();
        }
    }
}
