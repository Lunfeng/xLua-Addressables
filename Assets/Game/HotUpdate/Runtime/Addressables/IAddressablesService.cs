using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IAddressablesService : IHotUpdateService
    {
        bool IsInitialized { get; }
        Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken);
    }
}
