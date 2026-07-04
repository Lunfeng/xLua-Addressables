namespace Game.HotUpdate
{
    /// <summary>描述最终下载失败后应阻止启动还是使用稳定内容继续。</summary>
    public enum DownloadFailurePolicy
    {
        BlockStartup = 0,
        UseStableContent
    }
}

