using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>
    /// 负责 Addressables 的一次性初始化。本阶段不检查 Catalog，也不下载任何内容。
    /// </summary>
    public sealed class AddressablesService : IAddressablesService
    {
        private readonly SemaphoreSlim initializationGate = new SemaphoreSlim(1, 1);
        private bool hasCompleted;
        private HotUpdateResult completedResult;

        public string Name => nameof(AddressablesService);
        public bool IsInitialized { get; private set; }

        public async Task<HotUpdateResult> InitializeAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            try
            {
                // 防止同一帧或多个入口重复触发 Addressables 初始化。
                await initializationGate.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException exception)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Addressables initialization was cancelled while waiting for the initialization lock.",
                    exception);
            }

            try
            {
                // 初始化结果会被缓存，后续调用保持幂等，不创建新的无效操作句柄。
                if (hasCompleted)
                {
                    return completedResult;
                }

                HotUpdateResult invocationResult = await InitializeInternalAsync(cancellationToken);

                // 初始化已成功但调用者随后取消时，当前调用返回 Cancelled；缓存中仍保存真实成功状态。
                completedResult = IsInitialized && invocationResult.ErrorCode == HotUpdateErrorCode.Cancelled
                    ? HotUpdateResult.Succeeded("Addressables was already initialized by the cancelled operation.")
                    : invocationResult;
                hasCompleted = true;
                return invocationResult;
            }
            finally
            {
                initializationGate.Release();
            }
        }

        private async Task<HotUpdateResult> InitializeInternalAsync(CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            AsyncOperationHandle<IResourceLocator> handle = default;
            try
            {
                // false 表示关闭自动释放；这样可以在 await 后安全读取 Status、Result 和异常。
                handle = Addressables.InitializeAsync(false);

                // Addressables 初始化没有安全的强制取消 API。即使外部取消，也要等待内部操作结束后释放句柄。
                IResourceLocator locator = await handle.Task;
                stopwatch.Stop();

                if (handle.Status != AsyncOperationStatus.Succeeded || locator == null)
                {
                    Exception operationException = handle.OperationException;
                    AddressablesOperationException exception = new AddressablesOperationException(
                        "InitializeAsync",
                        operationException?.Message ?? "No resource locator was returned.",
                        operationException);
                    return CompleteFailure(exception, stopwatch.ElapsedMilliseconds);
                }

                // 初始化可能在等待期间收到取消；全局系统已成功初始化，但本次调用仍报告取消。
                IsInitialized = true;
                if (cancellationToken.IsCancellationRequested)
                {
                    return HotUpdateResult.Failed(
                        HotUpdateErrorCode.Cancelled,
                        $"Addressables initialized in {stopwatch.ElapsedMilliseconds} ms, but the caller was cancelled.");
                }

                return HotUpdateResult.Succeeded(
                    $"Addressables initialized successfully in {stopwatch.ElapsedMilliseconds} ms.");
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                AddressablesOperationException wrapped = exception as AddressablesOperationException ??
                    new AddressablesOperationException("InitializeAsync", exception.Message, exception);
                return CompleteFailure(wrapped, stopwatch.ElapsedMilliseconds);
            }
            finally
            {
                // 初始化句柄只负责观察操作结果；Addressables 全局状态由包内部继续持有。
                AddressablesHandleUtility.Release(ref handle);
            }
        }

        private static HotUpdateResult CompleteFailure(Exception exception, long elapsedMilliseconds)
        {
            return HotUpdateResult.Failed(
                HotUpdateErrorCode.AddressablesInitializeFailed,
                $"Addressables initialization failed after {elapsedMilliseconds} ms.",
                exception);
        }

        private static HotUpdateResult Cancelled()
        {
            return HotUpdateResult.Failed(
                HotUpdateErrorCode.Cancelled,
                "Addressables initialization was cancelled before it started.");
        }
    }
}
