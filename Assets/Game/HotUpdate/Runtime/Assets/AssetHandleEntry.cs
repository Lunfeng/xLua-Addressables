using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>保存一个共享资源句柄、加载任务和引用计数。</summary>
    public sealed class AssetHandleEntry
    {
        public AssetHandleEntry(
            AssetKey key,
            AsyncOperationHandle handle,
            Task<Object> loadingTask)
        {
            Key = key;
            Handle = handle;
            LoadingTask = loadingTask;
        }

        public object SyncRoot { get; } = new object();
        public AssetKey Key { get; }
        public AsyncOperationHandle Handle { get; set; }
        public Task<Object> LoadingTask { get; }
        public int ReferenceCount { get; set; }
        public int WaiterCount { get; set; }
        public bool IsLoaded { get; set; }
        public bool IsReleased { get; set; }
    }
}

