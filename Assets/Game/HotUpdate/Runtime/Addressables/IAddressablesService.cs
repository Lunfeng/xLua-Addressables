using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IAddressablesService : IHotUpdateService
    {
        Task<HotUpdateResult> InitializeAsync(HotUpdateContext context, CancellationToken cancellationToken);
    }
}

