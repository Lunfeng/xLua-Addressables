namespace Game.HotUpdate
{
    /// <summary>保存版本比较结论，供下载与 UI 模块决定后续行为。</summary>
    public sealed class VersionCheckResult
    {
        public VersionDecision Decision { get; set; }
        public string CurrentAppVersion { get; set; } = string.Empty;
        public bool ResourceChanged { get; set; }
        public bool LuaChanged { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
