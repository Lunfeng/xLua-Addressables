using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubCatalogUpdateService : ICatalogUpdateService
    {
        public string Name => nameof(StubCatalogUpdateService);

        public Task<HotUpdateResult> CheckForUpdatesAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            return Result(cancellationToken, "Stub catalog check completed; update is simulated.");
        }

        public Task<HotUpdateResult> UpdateCatalogsAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            return Result(cancellationToken, "Stub catalog update completed without Addressables access.");
        }

        private static Task<HotUpdateResult> Result(CancellationToken cancellationToken, string message)
        {
            return Task.FromResult(cancellationToken.IsCancellationRequested
                ? HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Catalog operation was cancelled.")
                : HotUpdateResult.Succeeded(message));
        }
    }
}

