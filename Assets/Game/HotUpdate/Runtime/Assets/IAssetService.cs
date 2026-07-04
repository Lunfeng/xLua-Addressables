using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IAssetService : IHotUpdateService
    {
        Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken);
        void ReleaseAll();
    }
}

