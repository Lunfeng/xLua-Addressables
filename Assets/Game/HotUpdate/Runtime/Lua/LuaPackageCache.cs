using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>
    /// 持有 Lua 模块字节和对应 Addressables 句柄；LuaService 关闭后必须统一释放。
    /// </summary>
    public sealed class LuaPackageCache : IDisposable
    {
        private readonly Dictionary<string, LuaModuleEntry> modules =
            new Dictionary<string, LuaModuleEntry>(StringComparer.Ordinal);
        private readonly List<AsyncOperationHandle<TextAsset>> assetHandles =
            new List<AsyncOperationHandle<TextAsset>>();

        public IReadOnlyDictionary<string, LuaModuleEntry> Modules => modules;
        public int ModuleCount => modules.Count;
        public long TotalBytes { get; private set; }
        public bool IsDisposed { get; private set; }

        public bool TryGetBytes(string moduleName, out byte[] bytes)
        {
            if (!IsDisposed && modules.TryGetValue(moduleName, out LuaModuleEntry entry))
            {
                bytes = entry.Bytes;
                return true;
            }

            bytes = null;
            return false;
        }

        internal void Add(LuaModuleEntry entry, AsyncOperationHandle<TextAsset> handle)
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(nameof(LuaPackageCache));
            }

            if (!modules.TryAdd(entry.ModuleName, entry))
            {
                throw new LuaPackageException(
                    $"Duplicate Lua module name '{entry.ModuleName}'.",
                    entry.Address,
                    entry.ModuleName);
            }

            assetHandles.Add(handle);
            TotalBytes += entry.Bytes.LongLength;
        }

        public void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }

            // 先释放所有 Addressables 引用，再清理模块表，避免资源句柄泄漏。
            for (int index = assetHandles.Count - 1; index >= 0; index--)
            {
                AsyncOperationHandle<TextAsset> handle = assetHandles[index];
                AddressablesHandleUtility.Release(ref handle);
            }

            assetHandles.Clear();
            modules.Clear();
            TotalBytes = 0;
            IsDisposed = true;
        }
    }
}

