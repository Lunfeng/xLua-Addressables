using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>记录一个由 Addressables 创建并追踪的 Prefab 实例。</summary>
    public sealed class AssetInstanceEntry
    {
        public AssetInstanceEntry(string address, GameObject instance, AsyncOperationHandle<GameObject> handle)
        {
            Address = address;
            Instance = instance;
            Handle = handle;
        }

        public string Address { get; }
        public GameObject Instance { get; }
        public AsyncOperationHandle<GameObject> Handle { get; set; }
    }
}

