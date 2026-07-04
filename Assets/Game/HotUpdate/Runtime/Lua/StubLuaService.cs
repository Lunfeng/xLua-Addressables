using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubLuaService : ILuaService
    {
        public string Name => nameof(StubLuaService);

        public Task<HotUpdateResult> StartAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(cancellationToken.IsCancellationRequested
                ? HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Lua start was cancelled.")
                : HotUpdateResult.Succeeded($"Stub Lua entry '{context.Config.EntryModule}' started; no Lua code was executed."));
        }

        public void Shutdown()
        {
        }
    }
}

