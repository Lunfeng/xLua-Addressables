using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubContentDownloadService : IContentDownloadService
    {
        public string Name => nameof(StubContentDownloadService);
        public event Action<ContentDownloadPlan> ConfirmationRequired
        {
            add { }
            remove { }
        }

        public Task<HotUpdateResult> CalculateDownloadSizeAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            context.DownloadSizeBytes = 0;
            context.Progress.TotalBytes = 0;
            return Task.FromResult(HotUpdateResult.Succeeded("Stub download size is 0 bytes."));
        }

        public Task<HotUpdateResult> DownloadContentAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            context.Progress.DownloadedBytes = context.Progress.TotalBytes;
            context.Progress.NormalizedProgress = 1f;
            return Task.FromResult(HotUpdateResult.Succeeded("Stub content download completed."));
        }

        public bool ResolveConfirmation(bool confirmed)
        {
            return false;
        }

        private static Task<HotUpdateResult> Cancelled()
        {
            return Task.FromResult(HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Download operation was cancelled."));
        }
    }
}
