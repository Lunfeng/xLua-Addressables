using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    public interface IAssetService : IHotUpdateService
    {
        bool IsInitialized { get; }
        Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<AssetLoadResult<T>> LoadAsync<T>(string address, CancellationToken cancellationToken) where T : Object;
        bool Release<T>(string address) where T : Object;
        Task<AssetInstanceResult> InstantiateAsync(
            string address,
            Transform parent,
            CancellationToken cancellationToken);
        bool ReleaseInstance(GameObject instance);
        void ReleaseAll();
    }
}
