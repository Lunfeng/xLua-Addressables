using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    public sealed class EnvironmentService : IEnvironmentService
    {
        public EnvironmentService(HotUpdateConfig config)
        {
            Config = config;
        }

        public string Name => nameof(EnvironmentService);
        public HotUpdateConfig Config { get; }

        public Task<HotUpdateResult> InitializeAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Environment initialization was cancelled."));
            }

            if (Config == null)
            {
                return Task.FromResult(HotUpdateResult.Failed(HotUpdateErrorCode.InvalidConfiguration, "HotUpdateConfig is null."));
            }

            return Task.FromResult(HotUpdateResult.Succeeded(
                $"Environment initialized: {Config.Environment}, mode: {Config.RunMode}."));
        }
    }
}

