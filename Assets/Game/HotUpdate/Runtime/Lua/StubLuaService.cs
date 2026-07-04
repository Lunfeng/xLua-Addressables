using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubLuaService : ILuaService
    {
        public string Name => nameof(StubLuaService);
        public bool IsRunning { get; private set; }

        public Task<HotUpdateResult> StartAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Lua start was cancelled."));
            }

            IsRunning = true;
            return Task.FromResult(HotUpdateResult.Succeeded(
                $"Stub Lua entry '{context.Config.EntryModule}' started; no Lua code was executed."));
        }

        public void Tick(float deltaTime)
        {
        }

        public void Shutdown()
        {
            IsRunning = false;
        }
    }
}
