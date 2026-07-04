using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace Game.HotUpdate
{
    /// <summary>
    /// 统一管理普通 Addressables 资源和 Prefab 实例。场景加载不属于本阶段范围。
    /// </summary>
    public sealed class AssetService : IAssetService
    {
        private readonly IAddressablesService addressablesService;
        private readonly IHotUpdateDiagnostics diagnostics;
        private readonly object syncRoot = new object();
        private readonly Dictionary<AssetKey, AssetHandleEntry> assetEntries =
            new Dictionary<AssetKey, AssetHandleEntry>();
        private readonly Dictionary<GameObject, AssetInstanceEntry> instanceEntries =
            new Dictionary<GameObject, AssetInstanceEntry>();
        private bool releaseRequested;

        public AssetService(
            IAddressablesService addressablesService,
            IHotUpdateDiagnostics diagnostics)
        {
            this.addressablesService = addressablesService;
            this.diagnostics = diagnostics;
        }

        public string Name => nameof(AssetService);
        public bool IsInitialized { get; private set; }

        public Task<HotUpdateResult> InitializeAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Asset service initialization was cancelled."));
            }

            if (context?.Config == null)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.AssetServiceInitializeFailed,
                    "Validated HotUpdateConfig is required by AssetService."));
            }

            lock (syncRoot)
            {
                if (releaseRequested)
                {
                    return Task.FromResult(HotUpdateResult.Failed(
                        HotUpdateErrorCode.AssetServiceInitializeFailed,
                        "AssetService has already been released."));
                }

                IsInitialized = true;
            }

            // Addressables 在后续独立状态初始化；这里只初始化服务自身的数据结构。
            return Task.FromResult(HotUpdateResult.Succeeded("Asset service initialized."));
        }

        public async Task<AssetLoadResult<T>> LoadAsync<T>(
            string address,
            CancellationToken cancellationToken) where T : Object
        {
            AssetKey key = new AssetKey(address, typeof(T));
            HotUpdateResult precondition = ValidateLoadPreconditions(key, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return new AssetLoadResult<T>(precondition);
            }

            AssetHandleEntry entry = GetOrCreateEntry<T>(key);
            lock (entry.SyncRoot)
            {
                if (entry.IsReleased)
                {
                    return new AssetLoadResult<T>(HotUpdateResult.Failed(
                        HotUpdateErrorCode.AssetLoadFailed,
                        $"Asset entry was released before loading: {key}."));
                }

                entry.WaiterCount++;
            }

            bool referenceAcquired = false;
            try
            {
                Object loaded = await entry.LoadingTask;
                lock (entry.SyncRoot)
                {
                    entry.WaiterCount--;
                    if (entry.IsReleased)
                    {
                        return new AssetLoadResult<T>(HotUpdateResult.Failed(
                            HotUpdateErrorCode.AssetLoadFailed,
                            $"Asset entry was released while loading: {key}."));
                    }

                    entry.IsLoaded = true;
                    entry.ReferenceCount++;
                    referenceAcquired = true;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    // 操作无法安全强制取消；加载完成后撤销本调用刚取得的引用。
                    Release<T>(key.Address);
                    referenceAcquired = false;
                    return new AssetLoadResult<T>(HotUpdateResult.Failed(
                        HotUpdateErrorCode.Cancelled,
                        $"Asset load completed after cancellation was requested: {key}."));
                }

                return new AssetLoadResult<T>(
                    HotUpdateResult.Succeeded($"Asset loaded: {key}."),
                    loaded as T);
            }
            catch (Exception exception)
            {
                lock (entry.SyncRoot)
                {
                    if (entry.WaiterCount > 0)
                    {
                        entry.WaiterCount--;
                    }
                }

                TryReleaseUnusedEntry(entry);
                AssetServiceException wrapped = exception as AssetServiceException ??
                    new AssetServiceException(key, exception.Message, exception);
                return new AssetLoadResult<T>(HotUpdateResult.Failed(
                    HotUpdateErrorCode.AssetLoadFailed,
                    wrapped.Message,
                    wrapped));
            }
            finally
            {
                if (!referenceAcquired)
                {
                    TryReleaseUnusedEntry(entry);
                }
            }
        }

        public bool Release<T>(string address) where T : Object
        {
            AssetKey key = new AssetKey(address, typeof(T));
            AssetHandleEntry entry;
            bool shouldRelease = false;

            lock (syncRoot)
            {
                if (!assetEntries.TryGetValue(key, out entry))
                {
                    return false;
                }

                lock (entry.SyncRoot)
                {
                    if (entry.IsReleased || entry.ReferenceCount <= 0)
                    {
                        return false;
                    }

                    entry.ReferenceCount--;
                    if (entry.ReferenceCount == 0 && entry.WaiterCount == 0 && entry.IsLoaded)
                    {
                        entry.IsReleased = true;
                        assetEntries.Remove(key);
                        shouldRelease = true;
                    }
                }
            }

            if (shouldRelease)
            {
                ReleaseEntryHandle(entry);
            }

            return true;
        }

        public async Task<AssetInstanceResult> InstantiateAsync(
            string address,
            Transform parent,
            CancellationToken cancellationToken)
        {
            string normalizedAddress = address?.Trim() ?? string.Empty;
            HotUpdateResult precondition = ValidateRuntimePreconditions(normalizedAddress, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return new AssetInstanceResult(precondition);
            }

            AsyncOperationHandle<GameObject> handle = default;
            GameObject createdInstance = null;
            try
            {
                // trackHandle=true，实例必须通过 Addressables.ReleaseInstance 释放。
                handle = Addressables.InstantiateAsync(normalizedAddress, parent, false, true);
                createdInstance = await handle.Task;
                if (handle.Status != AsyncOperationStatus.Succeeded || createdInstance == null)
                {
                    throw CreateAssetException(
                        new AssetKey(normalizedAddress, typeof(GameObject)),
                        "InstantiateAsync",
                        handle.OperationException);
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    ReleaseTrackedInstance(createdInstance, ref handle);
                    return new AssetInstanceResult(HotUpdateResult.Failed(
                        HotUpdateErrorCode.Cancelled,
                        $"Prefab instantiation completed after cancellation was requested: {normalizedAddress}."));
                }

                lock (syncRoot)
                {
                    if (releaseRequested)
                    {
                        ReleaseTrackedInstance(createdInstance, ref handle);
                        return new AssetInstanceResult(HotUpdateResult.Failed(
                            HotUpdateErrorCode.Cancelled,
                            "AssetService was released while instantiating a prefab."));
                    }

                    instanceEntries[createdInstance] = new AssetInstanceEntry(
                        normalizedAddress,
                        createdInstance,
                        handle);
                }

                return new AssetInstanceResult(
                    HotUpdateResult.Succeeded($"Prefab instantiated: {normalizedAddress}."),
                    createdInstance);
            }
            catch (Exception exception)
            {
                if (createdInstance != null)
                {
                    ReleaseTrackedInstance(createdInstance, ref handle);
                }
                else
                {
                    AddressablesHandleUtility.Release(ref handle);
                }
                AssetKey key = new AssetKey(normalizedAddress, typeof(GameObject));
                AssetServiceException wrapped = exception as AssetServiceException ??
                    new AssetServiceException(key, exception.Message, exception);
                return new AssetInstanceResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.AssetInstantiateFailed,
                    wrapped.Message,
                    wrapped));
            }
        }

        public bool ReleaseInstance(GameObject instance)
        {
            if (instance == null)
            {
                return false;
            }

            AssetInstanceEntry entry;
            lock (syncRoot)
            {
                if (!instanceEntries.TryGetValue(instance, out entry))
                {
                    return false;
                }

                instanceEntries.Remove(instance);
            }

            AsyncOperationHandle<GameObject> handle = entry.Handle;
            return ReleaseTrackedInstance(instance, ref handle);
        }

        public void ReleaseAll()
        {
            List<AssetHandleEntry> assets;
            List<AssetInstanceEntry> instances;
            lock (syncRoot)
            {
                releaseRequested = true;
                IsInitialized = false;
                assets = new List<AssetHandleEntry>(assetEntries.Values);
                instances = new List<AssetInstanceEntry>(instanceEntries.Values);
                assetEntries.Clear();
                instanceEntries.Clear();

                foreach (AssetHandleEntry entry in assets)
                {
                    lock (entry.SyncRoot)
                    {
                        entry.IsReleased = true;
                        entry.ReferenceCount = 0;
                    }
                }
            }

            if (assets.Count > 0 || instances.Count > 0)
            {
                diagnostics.LogWarning(
                    $"AssetService.ReleaseAll released {assets.Count} asset handle(s) and {instances.Count} instance(s).");
            }

            foreach (AssetInstanceEntry entry in instances)
            {
                AsyncOperationHandle<GameObject> handle = entry.Handle;
                ReleaseTrackedInstance(entry.Instance, ref handle);
            }

            foreach (AssetHandleEntry entry in assets)
            {
                ReleaseEntryHandle(entry);
            }
        }

        private AssetHandleEntry GetOrCreateEntry<T>(AssetKey key) where T : Object
        {
            lock (syncRoot)
            {
                if (assetEntries.TryGetValue(key, out AssetHandleEntry existing))
                {
                    return existing;
                }

                AsyncOperationHandle<T> typedHandle = Addressables.LoadAssetAsync<T>(key.Address);
                AssetHandleEntry created = new AssetHandleEntry(
                    key,
                    typedHandle,
                    AwaitAssetAsync(typedHandle, key));
                assetEntries.Add(key, created);
                return created;
            }
        }

        private static async Task<Object> AwaitAssetAsync<T>(
            AsyncOperationHandle<T> handle,
            AssetKey key) where T : Object
        {
            T asset = await handle.Task;
            if (handle.Status != AsyncOperationStatus.Succeeded || asset == null)
            {
                throw CreateAssetException(key, "LoadAssetAsync", handle.OperationException);
            }

            return asset;
        }

        private void TryReleaseUnusedEntry(AssetHandleEntry entry)
        {
            bool shouldRelease = false;
            lock (syncRoot)
            {
                if (!assetEntries.TryGetValue(entry.Key, out AssetHandleEntry current) ||
                    !ReferenceEquals(current, entry))
                {
                    return;
                }

                lock (entry.SyncRoot)
                {
                    if (!entry.IsReleased && entry.ReferenceCount == 0 && entry.WaiterCount == 0)
                    {
                        entry.IsReleased = true;
                        assetEntries.Remove(entry.Key);
                        shouldRelease = true;
                    }
                }
            }

            if (shouldRelease)
            {
                ReleaseEntryHandle(entry);
            }
        }

        private static void ReleaseEntryHandle(AssetHandleEntry entry)
        {
            AsyncOperationHandle handle = entry.Handle;
            AddressablesHandleUtility.Release(ref handle);
            entry.Handle = handle;
        }

        private static bool ReleaseTrackedInstance(
            GameObject instance,
            ref AsyncOperationHandle<GameObject> handle)
        {
            if (instance != null && Addressables.ReleaseInstance(instance))
            {
                handle = default;
                return true;
            }

            // 实例已被外部 Destroy 或 Addressables 未追踪时，至少释放仍有效的句柄。
            AddressablesHandleUtility.Release(ref handle);
            return false;
        }

        private HotUpdateResult ValidateLoadPreconditions(
            AssetKey key,
            CancellationToken cancellationToken)
        {
            return ValidateRuntimePreconditions(key.Address, cancellationToken);
        }

        private HotUpdateResult ValidateRuntimePreconditions(
            string address,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Asset operation was cancelled.");
            }

            if (string.IsNullOrWhiteSpace(address))
            {
                return HotUpdateResult.Failed(HotUpdateErrorCode.AssetLoadFailed, "Asset address is empty.");
            }

            lock (syncRoot)
            {
                if (!IsInitialized || releaseRequested)
                {
                    return HotUpdateResult.Failed(
                        HotUpdateErrorCode.AssetServiceInitializeFailed,
                        "AssetService is not initialized or has been released.");
                }
            }

            if (addressablesService == null || !addressablesService.IsInitialized)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.AddressablesInitializeFailed,
                    "Addressables must be initialized before loading assets.");
            }

            return HotUpdateResult.Succeeded();
        }

        private static AssetServiceException CreateAssetException(
            AssetKey key,
            string operation,
            Exception exception)
        {
            return new AssetServiceException(
                key,
                $"{operation} failed: {exception?.Message ?? "unsuccessful operation status"}.",
                exception);
        }
    }
}
