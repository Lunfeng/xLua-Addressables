using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    public sealed class StubAssetService : IAssetService
    {
        public string Name => nameof(StubAssetService);
        public bool IsInitialized { get; private set; }

        public Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Asset service initialization was cancelled."));
            }

            IsInitialized = true;
            return Task.FromResult(HotUpdateResult.Succeeded("Stub asset service initialized."));
        }

        public Task<AssetLoadResult<T>> LoadAsync<T>(string address, CancellationToken cancellationToken) where T : Object
        {
            return Task.FromResult(new AssetLoadResult<T>(HotUpdateResult.Failed(
                HotUpdateErrorCode.Unknown,
                "Stub asset service does not load assets.")));
        }

        public bool Release<T>(string address) where T : Object
        {
            return false;
        }

        public Task<AssetInstanceResult> InstantiateAsync(
            string address,
            Transform parent,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new AssetInstanceResult(HotUpdateResult.Failed(
                HotUpdateErrorCode.Unknown,
                "Stub asset service does not instantiate prefabs.")));
        }

        public bool ReleaseInstance(GameObject instance)
        {
            return false;
        }

        public void ReleaseAll()
        {
        }
    }
}
