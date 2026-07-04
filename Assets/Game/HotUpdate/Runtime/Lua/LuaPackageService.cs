using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace Game.HotUpdate
{
    /// <summary>
    /// 按 lua-core Label 加载 TextAsset，校验后建立同步可读的 Lua 模块字节缓存。
    /// </summary>
    public sealed class LuaPackageService : ILuaPackageService
    {
        private readonly IAddressablesService addressablesService;
        private readonly LuaModuleNameResolver moduleNameResolver = new LuaModuleNameResolver();
        private readonly SemaphoreSlim prepareGate = new SemaphoreSlim(1, 1);
        private readonly object cacheSync = new object();
        private LuaPackageCache activeCache;
        private string activeLabel = string.Empty;
        private string activeLuaVersion = string.Empty;
        private bool releaseRequested;

        public LuaPackageService(IAddressablesService addressablesService)
        {
            this.addressablesService = addressablesService;
        }

        public string Name => nameof(LuaPackageService);

        public async Task<HotUpdateResult> PrepareAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult precondition = ValidatePreconditions(context, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return precondition;
            }

            try
            {
                await prepareGate.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException exception)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Lua package preparation was cancelled while waiting for the operation lock.",
                    exception);
            }

            try
            {
                string requestedVersion = context.ActiveManifest.LuaVersion ?? string.Empty;
                string requestedLabel = context.Config.LuaLabel ?? string.Empty;
                LuaPackageCache reusableCache = GetReusableCache(requestedLabel, requestedVersion);
                if (reusableCache != null)
                {
                    context.LuaPackageCache = reusableCache;
                    return HotUpdateResult.Succeeded(
                        $"Lua package already prepared; modules={reusableCache.ModuleCount}, bytes={reusableCache.TotalBytes}.");
                }

                // Label 或 luaVersion 变化时释放旧包，避免把上个版本的模块注入新 Lua 环境。
                ClearActiveCache();

                return await PrepareInternalAsync(context, cancellationToken);
            }
            finally
            {
                prepareGate.Release();
            }
        }

        public void Release()
        {
            lock (cacheSync)
            {
                releaseRequested = true;
            }

            ClearActiveCache();
        }

        private async Task<HotUpdateResult> PrepareInternalAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            AsyncOperationHandle<IList<IResourceLocation>> locationHandle = default;
            List<AsyncOperationHandle<TextAsset>> assetHandles = new List<AsyncOperationHandle<TextAsset>>();
            bool handlesTransferred = false;

            try
            {
                string label = context.Config.LuaLabel;
                locationHandle = Addressables.LoadResourceLocationsAsync(label, typeof(TextAsset));
                IList<IResourceLocation> locations = await locationHandle.Task;
                if (locationHandle.Status != AsyncOperationStatus.Succeeded || locations == null)
                {
                    throw CreateOperationException("LoadResourceLocationsAsync", locationHandle.OperationException);
                }

                if (locations.Count == 0)
                {
                    throw new LuaPackageException(
                        $"Label '{label}' does not contain any TextAsset Lua scripts.");
                }

                // 先启动所有加载操作，随后逐个 await；这样既保留 Address 映射，也允许并行加载。
                foreach (IResourceLocation location in locations)
                {
                    assetHandles.Add(Addressables.LoadAssetAsync<TextAsset>(location));
                }

                List<Task<TextAsset>> loadTasks = new List<Task<TextAsset>>(assetHandles.Count);
                for (int index = 0; index < assetHandles.Count; index++)
                {
                    loadTasks.Add(assetHandles[index].Task);
                }

                // Task.WhenAll 会等待全部并行操作收尾，即使其中一个失败，finally 也不会释放仍在运行的句柄。
                await Task.WhenAll(loadTasks);

                LuaPackageCache cache = new LuaPackageCache();
                for (int index = 0; index < locations.Count; index++)
                {
                    IResourceLocation location = locations[index];
                    AsyncOperationHandle<TextAsset> handle = assetHandles[index];
                    if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                    {
                        throw CreateOperationException("LoadAssetAsync<TextAsset>", handle.OperationException);
                    }

                    string address = location.PrimaryKey;
                    if (!moduleNameResolver.TryResolve(address, out string moduleName, out string resolveError))
                    {
                        throw new LuaPackageException(resolveError, address);
                    }

                    byte[] bytes = handle.Result.bytes;
                    if (bytes == null || bytes.Length == 0)
                    {
                        throw new LuaPackageException(
                            $"Lua module '{moduleName}' is empty.",
                            address,
                            moduleName);
                    }

                    cache.Add(new LuaModuleEntry(moduleName, address, bytes), handle);
                }

                string entryModule = moduleNameResolver.NormalizeRequestedModule(context.ActiveManifest.EntryModule);
                if (string.IsNullOrEmpty(entryModule) || !cache.Modules.ContainsKey(entryModule))
                {
                    throw new LuaPackageException(
                        $"Required Lua entry module '{entryModule}' was not found.",
                        moduleName: entryModule);
                }

                if (cancellationToken.IsCancellationRequested || !TryActivateCache(
                        cache,
                        context,
                        context.Config.LuaLabel,
                        context.ActiveManifest.LuaVersion))
                {
                    return HotUpdateResult.Failed(
                        HotUpdateErrorCode.Cancelled,
                        "Lua package loaded after cancellation or release was requested.");
                }

                // Cache 已接管所有资产句柄；本方法 finally 不再释放它们。
                handlesTransferred = true;

                return HotUpdateResult.Succeeded(
                    $"Lua package prepared: modules={cache.ModuleCount}, bytes={cache.TotalBytes}, entry={entryModule}.");
            }
            catch (Exception exception)
            {
                LuaPackageException packageException = exception as LuaPackageException ??
                    new LuaPackageException("Lua package preparation failed.", innerException: exception);
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.LuaPrepareFailed,
                    packageException.Message,
                    packageException);
            }
            finally
            {
                AddressablesHandleUtility.Release(ref locationHandle);
                if (!handlesTransferred)
                {
                    ReleaseHandles(assetHandles);
                }
            }
        }

        private HotUpdateResult ValidatePreconditions(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Lua package preparation was cancelled before it started.");
            }

            lock (cacheSync)
            {
                if (releaseRequested)
                {
                    return HotUpdateResult.Failed(
                        HotUpdateErrorCode.Cancelled,
                        "Lua package service has been released.");
                }
            }

            if (context?.Config == null || context.ActiveManifest == null)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.LuaPrepareFailed,
                    "Validated config and active manifest are required before Lua preparation.");
            }

            if (string.IsNullOrWhiteSpace(context.Config.LuaLabel))
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.LuaPrepareFailed,
                    "LuaLabel is not configured.");
            }

            if (addressablesService == null || !addressablesService.IsInitialized)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.LuaPrepareFailed,
                    "Addressables must be initialized before Lua preparation.");
            }

            return HotUpdateResult.Succeeded();
        }

        private static void ReleaseHandles(List<AsyncOperationHandle<TextAsset>> handles)
        {
            for (int index = handles.Count - 1; index >= 0; index--)
            {
                AsyncOperationHandle<TextAsset> handle = handles[index];
                AddressablesHandleUtility.Release(ref handle);
            }
        }

        private LuaPackageCache GetReusableCache(string label, string luaVersion)
        {
            lock (cacheSync)
            {
                if (!releaseRequested && activeCache != null && !activeCache.IsDisposed &&
                    string.Equals(activeLabel, label, StringComparison.Ordinal) &&
                    string.Equals(activeLuaVersion, luaVersion, StringComparison.Ordinal))
                {
                    return activeCache;
                }

                return null;
            }
        }

        private bool TryActivateCache(
            LuaPackageCache cache,
            HotUpdateContext context,
            string label,
            string luaVersion)
        {
            lock (cacheSync)
            {
                if (releaseRequested)
                {
                    return false;
                }

                activeCache = cache;
                activeLabel = label ?? string.Empty;
                activeLuaVersion = luaVersion ?? string.Empty;
                context.LuaPackageCache = cache;
                return true;
            }
        }

        private void ClearActiveCache()
        {
            LuaPackageCache cache;
            lock (cacheSync)
            {
                cache = activeCache;
                activeCache = null;
                activeLabel = string.Empty;
                activeLuaVersion = string.Empty;
            }

            cache?.Dispose();
        }

        private static AddressablesOperationException CreateOperationException(
            string operationName,
            Exception exception)
        {
            return exception as AddressablesOperationException ?? new AddressablesOperationException(
                operationName,
                exception?.Message ?? "Addressables returned an unsuccessful operation status.",
                exception);
        }
    }
}
