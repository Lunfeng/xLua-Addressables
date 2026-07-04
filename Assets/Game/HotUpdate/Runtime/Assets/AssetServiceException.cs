using System;

namespace Game.HotUpdate
{
    /// <summary>为资源加载异常补充 Address 和资源类型。</summary>
    public sealed class AssetServiceException : Exception
    {
        public AssetServiceException(AssetKey key, string message, Exception innerException = null)
            : base($"Asset operation failed for '{key}': {message}", innerException)
        {
            Key = key;
        }

        public AssetKey Key { get; }
    }
}

