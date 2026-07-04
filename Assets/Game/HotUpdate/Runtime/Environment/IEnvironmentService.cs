using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface IEnvironmentService : IHotUpdateService
    {
        HotUpdateConfig Config { get; }
        Task<HotUpdateResult> InitializeAsync(CancellationToken cancellationToken);
    }
}

