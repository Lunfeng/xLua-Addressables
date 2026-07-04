using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface ICatalogUpdateService : IHotUpdateService
    {
        Task<HotUpdateResult> CheckForUpdatesAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<HotUpdateResult> UpdateCatalogsAsync(HotUpdateContext context, CancellationToken cancellationToken);
    }
}

