using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IVersionService : IHotUpdateService
    {
        Task<HotUpdateResult> LoadBuiltinManifestAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<HotUpdateResult> FetchRemoteManifestAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<HotUpdateResult> CheckCompatibilityAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<HotUpdateResult> CommitStableManifestAsync(HotUpdateContext context, CancellationToken cancellationToken);
    }
}
