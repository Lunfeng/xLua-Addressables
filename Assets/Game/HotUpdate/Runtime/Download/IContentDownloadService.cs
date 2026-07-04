using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IContentDownloadService : IHotUpdateService
    {
        Task<HotUpdateResult> CalculateDownloadSizeAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<HotUpdateResult> DownloadContentAsync(HotUpdateContext context, CancellationToken cancellationToken);
    }
}

