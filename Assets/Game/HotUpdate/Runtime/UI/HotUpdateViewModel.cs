namespace Game.HotUpdate
{
    /// <summary>保存视图需要的纯展示状态。</summary>
    public sealed class HotUpdateViewModel
    {
        public HotUpdateStage Stage { get; set; } = HotUpdateStage.Idle;
        public string StageText { get; set; } = "等待启动";
        public string Message { get; set; } = string.Empty;
        public string ErrorText { get; set; } = string.Empty;
        public long DownloadedBytes { get; set; }
        public long TotalBytes { get; set; }
        public float Progress { get; set; }
        public bool ShowConfirmation { get; set; }
        public bool ShowRetry { get; set; }
        public bool IsForceUpdate { get; set; }
    }
}

