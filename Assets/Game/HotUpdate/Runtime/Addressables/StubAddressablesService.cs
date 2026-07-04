using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubAddressablesService : IAddressablesService
    {
        public string Name => nameof(StubAddressablesService);
        public bool IsInitialized { get; private set; }

        public Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Addressables initialization was cancelled."));
            }

            IsInitialized = true;
            return Task.FromResult(HotUpdateResult.Succeeded("Stub Addressables initialization completed."));
        }
    }
}
