using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubAddressablesService : IAddressablesService
    {
        public string Name => nameof(StubAddressablesService);

        public Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(cancellationToken.IsCancellationRequested
                ? HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Addressables initialization was cancelled.")
                : HotUpdateResult.Succeeded("Stub Addressables initialization completed."));
        }
    }
}

