namespace Game.HotUpdate
{
    /// <summary>描述版本检查完成后 Bootstrap 应采取的动作。</summary>
    public enum VersionDecision
    {
        Continue = 0,
        UpdateContent,
        MandatoryContentUpdate,
        ForceAppUpdate,
        UseStableFallback
    }
}
