using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    public sealed class HotUpdateLauncher : MonoBehaviour
    {
        [SerializeField] private bool runOnStart = true;
        [SerializeField] private HotUpdateConfig config = new HotUpdateConfig();

        private CancellationTokenSource cancellationSource;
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
            assetService = new StubAssetService();
            luaService = new StubLuaService();

            Bootstrap = new HotUpdateBootstrap(
                new EnvironmentService(config),
                new VersionService(),
                new StubAddressablesService(),
                new StubCatalogUpdateService(),
                new StubContentDownloadService(),
                assetService,
                new StubLuaPackageService(),
                luaService,
                diagnostics);

            HotUpdateContext context = new HotUpdateContext(config, cancellationSource.Token);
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

