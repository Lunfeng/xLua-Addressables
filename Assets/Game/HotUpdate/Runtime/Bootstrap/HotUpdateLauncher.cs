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
        private IAddressablesService addressablesService;
        private ICatalogUpdateService catalogUpdateService;
        private IAssetService assetService;
        private ILuaService luaService;

        public HotUpdateBootstrap Bootstrap { get; private set; }

        private async void Start()
        {
            if (runOnStart)
            {
                await RunAsync();
            }
        }

        public Task<HotUpdateResult> RunAsync()
        {
            cancellationSource?.Cancel();
            cancellationSource?.Dispose();
            cancellationSource = new CancellationTokenSource();

            IHotUpdateDiagnostics diagnostics = new HotUpdateDiagnostics();
            // Launcher 生命周期内复用同一实例，重复 RunAsync 不会重复初始化 Addressables。
            addressablesService ??= new AddressablesService();
            catalogUpdateService ??= new CatalogUpdateService(addressablesService);
            assetService = new StubAssetService();
            luaService = new StubLuaService();
            EnvironmentService environmentService = new EnvironmentService(environmentProfiles);

            Bootstrap = new HotUpdateBootstrap(
                environmentService,
                new VersionService(),
                addressablesService,
                catalogUpdateService,
                new StubContentDownloadService(),
                assetService,
                new StubLuaPackageService(),
                luaService,
                diagnostics);

            // 配置由 Initialize 阶段解析后写入 Context，此处有意传入 null。
            HotUpdateContext context = new HotUpdateContext(null, cancellationSource.Token);
            return Bootstrap.RunAsync(context, cancellationSource.Token);
        }

        private void OnDestroy()
        {
            cancellationSource?.Cancel();
            cancellationSource?.Dispose();
            cancellationSource = null;
            luaService?.Shutdown();
            assetService?.ReleaseAll();
        }
    }
}
