using System.Threading;

namespace Game.HotUpdate
{
    public sealed class HotUpdateContext
    {
        public HotUpdateContext(HotUpdateConfig config, CancellationToken cancellationToken)
        {
            Config = config;
            CancellationToken = cancellationToken;
            Progress = new HotUpdateProgress();
        }

        public HotUpdateConfig Config { get; }
        public HotUpdateManifest BuiltinManifest { get; set; }
        public HotUpdateManifest RemoteManifest { get; set; }
        public HotUpdateManifest ActiveManifest { get; set; }
        public VersionCheckResult VersionCheckResult { get; set; }
        public bool UsedFallbackManifest { get; set; }
        public HotUpdateProgress Progress { get; }
        public long DownloadSizeBytes { get; set; }
        public CancellationToken CancellationToken { get; }
    }
}
