using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubAssetService : IAssetService
    {
        public string Name => nameof(StubAssetService);

        public Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(cancellationToken.IsCancellationRequested
                ? HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Asset service initialization was cancelled.")
                : HotUpdateResult.Succeeded("Stub asset service initialized."));
        }

        public void ReleaseAll()
        {
        }
    }
}

