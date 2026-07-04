using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>返回 Addressables 实例化结果。</summary>
    public sealed class AssetInstanceResult
    {
        public AssetInstanceResult(HotUpdateResult result, GameObject instance = null)
        {
            Result = result;
            Instance = instance;
        }

        public HotUpdateResult Result { get; }
        public GameObject Instance { get; }
        public bool IsSuccess => Result.IsSuccess && Instance != null;
    }
}

