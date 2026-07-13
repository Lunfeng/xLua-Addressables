using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using XLua;

namespace Game.HotUpdate
{
    /// <summary>
    /// 把 IAssetService 的泛型异步 API 转换成 Lua 可调用的请求 ID + 回调 API。
    /// 每个成功结果由桥接持有一次引用，Lua 调用 Release 或桥接关闭时释放。
    /// </summary>
    public sealed class LuaAssetBridge : ILuaAssetBridge
    {
        private readonly IAssetService assetService;
        private readonly IHotUpdateDiagnostics diagnostics;
        private readonly object syncRoot = new object();
        private readonly Dictionary<long, PendingRequest> pendingRequests =
            new Dictionary<long, PendingRequest>();
        private readonly Dictionary<long, OwnedAsset> ownedAssets =
            new Dictionary<long, OwnedAsset>();
        private readonly CancellationTokenSource lifetimeCancellation = new CancellationTokenSource();

        private long nextId;
        private bool isDisposed;

        public LuaAssetBridge(IAssetService assetService, IHotUpdateDiagnostics diagnostics)
        {
            this.assetService = assetService ?? throw new ArgumentNullException(nameof(assetService));
            this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        public long LoadSprite(string address, LuaFunction callback)
        {
            return BeginRequest(address, LuaAssetKind.Sprite, callback, LoadSpriteAsync);
        }

        public long LoadAudioClip(string address, LuaFunction callback)
        {
            return BeginRequest(address, LuaAssetKind.AudioClip, callback, LoadAudioClipAsync);
        }

        public long Instantiate(string address, LuaFunction callback)
        {
            return BeginRequest(address, LuaAssetKind.PrefabInstance, callback, InstantiateAsync);
        }

        public bool IsLoaded(long handleId)
        {
            lock (syncRoot)
            {
                return ownedAssets.ContainsKey(handleId);
            }
        }

        public bool Release(long handleId)
        {
            OwnedAsset owned;
            lock (syncRoot)
            {
                if (!ownedAssets.TryGetValue(handleId, out owned))
                {
                    return false;
                }

                ownedAssets.Remove(handleId);
            }

            ReleaseOwnedAsset(owned);
            return true;
        }

        public void ReleaseAll()
        {
            List<OwnedAsset> assets;
            lock (syncRoot)
            {
                assets = new List<OwnedAsset>(ownedAssets.Values);
                ownedAssets.Clear();
            }

            foreach (OwnedAsset owned in assets)
            {
                ReleaseOwnedAsset(owned);
            }
        }

        public void Dispose()
        {
            List<LuaFunction> callbacks;
            lock (syncRoot)
            {
                if (isDisposed)
                {
                    return;
                }

                isDisposed = true;
                callbacks = new List<LuaFunction>(pendingRequests.Count);
                foreach (PendingRequest pending in pendingRequests.Values)
                {
                    callbacks.Add(pending.Callback);
                }
                pendingRequests.Clear();
            }

            // 先取消未完成请求，再释放 LuaFunction，避免 LuaEnv 销毁后仍触发回调。
            lifetimeCancellation.Cancel();
            foreach (LuaFunction callback in callbacks)
            {
                callback?.Dispose();
            }

            ReleaseAll();
            lifetimeCancellation.Dispose();
        }

        private long BeginRequest(
            string address,
            LuaAssetKind kind,
            LuaFunction callback,
            Func<long, string, CancellationToken, Task<CompletedAsset>> operation)
        {
            if (callback == null)
            {
                diagnostics.LogWarning($"Lua asset request rejected because callback is null: {kind} '{address}'.");
                return 0;
            }

            long requestId;
            lock (syncRoot)
            {
                if (isDisposed)
                {
                    callback.Dispose();
                    return 0;
                }

                requestId = ++nextId;
                pendingRequests.Add(requestId, new PendingRequest(callback));
            }

            // Lua 调用端不等待 Task；所有异常都在桥接内部转换为失败回调。
            _ = RunRequestAsync(requestId, address, kind, operation);
            return requestId;
        }

        private async Task RunRequestAsync(
            long requestId,
            string address,
            LuaAssetKind kind,
            Func<long, string, CancellationToken, Task<CompletedAsset>> operation)
        {
            CompletedAsset completed;
            try
            {
                completed = await operation(requestId, address, lifetimeCancellation.Token);
            }
            catch (Exception exception)
            {
                completed = CompletedAsset.Failed(HotUpdateResult.Failed(
                    HotUpdateErrorCode.AssetLoadFailed,
                    $"Unexpected Lua asset bridge failure: {exception.Message}",
                    exception));
            }

            LuaFunction callback = TakeCallback(requestId);
            if (callback == null)
            {
                // Dispose 可能发生在 Addressables 收尾之前；成功结果必须立即撤销所有权。
                if (completed.Owned != null)
                {
                    ReleaseOwnedAsset(completed.Owned);
                }
                return;
            }

            LuaAssetResponse response;
            if (completed.Result.IsSuccess && completed.Owned != null)
            {
                bool accepted;
                lock (syncRoot)
                {
                    accepted = !isDisposed;
                    if (accepted)
                    {
                        ownedAssets.Add(requestId, completed.Owned);
                    }
                }

                if (!accepted)
                {
                    // 生命周期已结束，不能把新句柄交给即将销毁的 LuaEnv。
                    ReleaseOwnedAsset(completed.Owned);
                    callback.Dispose();
                    return;
                }

                response = LuaAssetResponse.Succeeded(
                    requestId,
                    requestId,
                    kind,
                    completed.Owned.Value,
                    completed.Result.Message);
            }
            else
            {
                response = LuaAssetResponse.Failed(requestId, kind, completed.Result);
            }

            try
            {
                callback.Call(response);
            }
            catch (Exception exception)
            {
                diagnostics.LogError(
                    HotUpdateErrorCode.LuaRuntimeFailed,
                    $"Lua asset callback failed for request {requestId}.",
                    exception);
            }
            finally
            {
                callback.Dispose();
            }
        }

        private async Task<CompletedAsset> LoadSpriteAsync(
            long requestId,
            string address,
            CancellationToken cancellationToken)
        {
            AssetLoadResult<Sprite> result = await assetService.LoadAsync<Sprite>(address, cancellationToken);
            return result.IsSuccess
                ? CompletedAsset.Succeeded(result.Result, new OwnedAsset(address, LuaAssetKind.Sprite, result.Asset))
                : CompletedAsset.Failed(result.Result);
        }

        private async Task<CompletedAsset> LoadAudioClipAsync(
            long requestId,
            string address,
            CancellationToken cancellationToken)
        {
            AssetLoadResult<AudioClip> result = await assetService.LoadAsync<AudioClip>(address, cancellationToken);
            return result.IsSuccess
                ? CompletedAsset.Succeeded(result.Result, new OwnedAsset(address, LuaAssetKind.AudioClip, result.Asset))
                : CompletedAsset.Failed(result.Result);
        }

        private async Task<CompletedAsset> InstantiateAsync(
            long requestId,
            string address,
            CancellationToken cancellationToken)
        {
            AssetInstanceResult result = await assetService.InstantiateAsync(address, null, cancellationToken);
            return result.IsSuccess
                ? CompletedAsset.Succeeded(
                    result.Result,
                    new OwnedAsset(address, LuaAssetKind.PrefabInstance, result.Instance))
                : CompletedAsset.Failed(result.Result);
        }

        private LuaFunction TakeCallback(long requestId)
        {
            lock (syncRoot)
            {
                if (!pendingRequests.TryGetValue(requestId, out PendingRequest pending))
                {
                    return null;
                }

                pendingRequests.Remove(requestId);
                return pending.Callback;
            }
        }

        private void ReleaseOwnedAsset(OwnedAsset owned)
        {
            switch (owned.Kind)
            {
                case LuaAssetKind.Sprite:
                    assetService.Release<Sprite>(owned.Address);
                    break;
                case LuaAssetKind.AudioClip:
                    assetService.Release<AudioClip>(owned.Address);
                    break;
                case LuaAssetKind.PrefabInstance:
                    assetService.ReleaseInstance(owned.Value as GameObject);
                    break;
                default:
                    diagnostics.LogWarning($"Unknown Lua asset kind cannot be released: {owned.Kind}.");
                    break;
            }
        }

        private sealed class PendingRequest
        {
            public PendingRequest(LuaFunction callback)
            {
                Callback = callback;
            }

            public LuaFunction Callback { get; }
        }

        private sealed class OwnedAsset
        {
            public OwnedAsset(string address, LuaAssetKind kind, UnityEngine.Object value)
            {
                Address = address;
                Kind = kind;
                Value = value;
            }

            public string Address { get; }
            public LuaAssetKind Kind { get; }
            public UnityEngine.Object Value { get; }
        }

        private sealed class CompletedAsset
        {
            private CompletedAsset(HotUpdateResult result, OwnedAsset owned)
            {
                Result = result;
                Owned = owned;
            }

            public HotUpdateResult Result { get; }
            public OwnedAsset Owned { get; }

            public static CompletedAsset Succeeded(HotUpdateResult result, OwnedAsset owned)
            {
                return new CompletedAsset(result, owned);
            }

            public static CompletedAsset Failed(HotUpdateResult result)
            {
                return new CompletedAsset(result, null);
            }
        }
    }
}
