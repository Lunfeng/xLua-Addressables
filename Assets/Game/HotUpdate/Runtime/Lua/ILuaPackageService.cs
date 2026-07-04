using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public interface ILuaPackageService : IHotUpdateService
    {
        Task<HotUpdateResult> PrepareAsync(HotUpdateContext context, CancellationToken cancellationToken);
        void Release();
    }
}
