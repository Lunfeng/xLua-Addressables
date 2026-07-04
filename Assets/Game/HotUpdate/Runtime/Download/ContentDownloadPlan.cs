using System.Collections.Generic;

namespace Game.HotUpdate
{
    /// <summary>
    /// 保存下载大小计算结果和执行状态；状态机阶段之间不传递 Addressables 句柄。
    /// </summary>
    public sealed class ContentDownloadPlan
    {
        public bool CalculationCompleted { get; set; }
        public bool DownloadCompleted { get; set; }
        public bool IsConfirmed { get; set; }
        public bool UsedStableContent { get; set; }
        public int AttemptCount { get; set; }
        public long TotalBytes { get; set; }
        public string FailureReason { get; set; } = string.Empty;
        public DownloadPromptPolicy PromptPolicy { get; set; }
        public DownloadFailurePolicy FailurePolicy { get; set; }
        public List<string> Labels { get; } = new List<string>();

        public bool RequiresDownload => TotalBytes > 0 && !UsedStableContent;
    }
}

