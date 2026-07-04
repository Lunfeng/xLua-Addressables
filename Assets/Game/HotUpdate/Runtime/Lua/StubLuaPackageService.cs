using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class StubLuaPackageService : ILuaPackageService
    {
        public string Name => nameof(StubLuaPackageService);

        public Task<HotUpdateResult> PrepareAsync(HotUpdateContext context, CancellationToken cancellationToken)
        {
            return Task.FromResult(cancellationToken.IsCancellationRequested
                ? HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Lua package preparation was cancelled.")
                : HotUpdateResult.Succeeded($"Stub Lua package prepared for label '{context.Config.LuaLabel}'."));
        }

        public void Release()
        {
        }
    }
}
