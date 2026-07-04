using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>
    /// 集中处理 Addressables 句柄释放，避免重复释放或遗漏结构体句柄清空。
    /// </summary>
    public static class AddressablesHandleUtility
    {
        public static void Release(ref AsyncOperationHandle handle)
        {
            if (handle.IsValid())
            {
                Addressables.Release(handle);
            }

            handle = default;
        }

        public static void Release<T>(ref AsyncOperationHandle<T> handle)
        {
            if (handle.IsValid())
            {
                Addressables.Release(handle);
            }

            handle = default;
        }
    }
}
