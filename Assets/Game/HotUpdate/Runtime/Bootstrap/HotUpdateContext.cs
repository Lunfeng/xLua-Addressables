using System.Threading;
using System;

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

        // Environment 阶段成功后赋值，后续服务只能使用已经校验通过的配置。
        public HotUpdateConfig Config { get; set; }
        public HotUpdateManifest BuiltinManifest { get; set; }
        public HotUpdateManifest RemoteManifest { get; set; }
        public HotUpdateManifest ActiveManifest { get; set; }
        public VersionCheckResult VersionCheckResult { get; set; }
        public bool UsedFallbackManifest { get; set; }
        public CatalogUpdatePlan CatalogUpdatePlan { get; set; }
        public CatalogUpdateResult CatalogUpdateResult { get; set; }
        public ContentDownloadPlan DownloadPlan { get; set; }
        public LuaPackageCache LuaPackageCache { get; set; }
        public HotUpdateProgress Progress { get; }
        public long DownloadSizeBytes { get; set; }
        public CancellationToken CancellationToken { get; }

        public event Action<HotUpdateProgress> ProgressChanged;

        /// <summary>通知 UI 当前 Progress 对象已更新；事件始终在 Unity 主线程触发。</summary>
        public void NotifyProgressChanged()
        {
            ProgressChanged?.Invoke(Progress);
        }
    }
}
