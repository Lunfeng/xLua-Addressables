namespace Game.HotUpdate
{
    /// <summary>将 Manifest 数据与统一错误结果一起返回，避免异步接口使用 out 参数。</summary>
    public sealed class ManifestLoadResult
    {
        public ManifestLoadResult(HotUpdateResult result, HotUpdateManifest manifest = null)
        {
            Result = result;
            Manifest = manifest;
        }

        public HotUpdateResult Result { get; }
        public HotUpdateManifest Manifest { get; }
        public bool IsSuccess => Result.IsSuccess && Manifest != null;
    }
}
