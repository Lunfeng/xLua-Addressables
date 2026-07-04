using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>统一返回资源值与 HotUpdateResult，避免通过异常表达预期加载失败。</summary>
    public sealed class AssetLoadResult<T> where T : Object
    {
        public AssetLoadResult(HotUpdateResult result, T asset = null)
        {
            Result = result;
            Asset = asset;
        }

        public HotUpdateResult Result { get; }
        public T Asset { get; }
        public bool IsSuccess => Result.IsSuccess && Asset != null;
    }
}

