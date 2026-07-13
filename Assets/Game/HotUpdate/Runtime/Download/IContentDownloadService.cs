using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IContentDownloadService : IHotUpdateService
    {
        event Action<ContentDownloadPlan> ConfirmationRequired;
        Task<HotUpdateResult> CalculateDownloadSizeAsync(HotUpdateContext context, CancellationToken cancellationToken);
        Task<HotUpdateResult> DownloadContentAsync(HotUpdateContext context, CancellationToken cancellationToken);
        bool ResolveConfirmation(bool confirmed);
    }
}
