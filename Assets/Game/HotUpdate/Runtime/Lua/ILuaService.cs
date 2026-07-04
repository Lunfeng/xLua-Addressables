using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface ILuaService : IHotUpdateService
    {
        Task<HotUpdateResult> StartAsync(HotUpdateContext context, CancellationToken cancellationToken);
        void Shutdown();
    }
}

