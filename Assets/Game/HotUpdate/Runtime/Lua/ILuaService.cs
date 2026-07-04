using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface ILuaService : IHotUpdateService
    {
        bool IsRunning { get; }
        Task<HotUpdateResult> StartAsync(HotUpdateContext context, CancellationToken cancellationToken);
        void Tick(float deltaTime);
        void Shutdown();
    }
}
