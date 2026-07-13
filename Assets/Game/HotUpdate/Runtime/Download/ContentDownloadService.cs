using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>
    /// 计算启动必需 Labels 的下载大小并下载其依赖。本服务不加载具体资源或 Lua 脚本。
    /// </summary>
    public sealed class ContentDownloadService : IContentDownloadService
    {
        private readonly IAddressablesService addressablesService;
        private readonly SemaphoreSlim operationGate = new SemaphoreSlim(1, 1);
        private readonly object confirmationSync = new object();
        private TaskCompletionSource<bool> confirmationSource;

        public ContentDownloadService(IAddressablesService addressablesService)
        {
            this.addressablesService = addressablesService;
        }

        public string Name => nameof(ContentDownloadService);
        public event Action<ContentDownloadPlan> ConfirmationRequired;

        public bool ResolveConfirmation(bool confirmed)
        {
            lock (confirmationSync)
            {
                return confirmationSource?.TrySetResult(confirmed) == true;
            }
        }

        public async Task<HotUpdateResult> CalculateDownloadSizeAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult precondition = ValidatePreconditions(context, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return precondition;
            }

            if (context.DownloadPlan?.CalculationCompleted == true)
            {
                return HotUpdateResult.Succeeded("Download size already calculated; cached plan reused.");
            }

            HotUpdateResult lockResult = await EnterGateAsync(cancellationToken);
            if (!lockResult.IsSuccess)
            {
                return lockResult;
            }

            try
            {
                if (context.DownloadPlan?.CalculationCompleted == true)
                {
                    return HotUpdateResult.Succeeded("Download size already calculated; cached plan reused.");
                }

                return await CalculateInternalAsync(context, cancellationToken);
            }
            finally
            {
                operationGate.Release();
            }
        }

        public async Task<HotUpdateResult> DownloadContentAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult precondition = ValidatePreconditions(context, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return precondition;
            }

            ContentDownloadPlan plan = context.DownloadPlan;
            if (plan == null || !plan.CalculationCompleted)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.DownloadSizeCheckFailed,
                    "Content download cannot start before size calculation.");
            }

            if (plan.DownloadCompleted)
            {
                return HotUpdateResult.Succeeded("Content download already completed; cached result reused.");
            }

            if (!plan.RequiresDownload)
            {
                plan.DownloadCompleted = true;
                SetProgress(context, plan.TotalBytes, plan.TotalBytes, "No content download is required.");
                return HotUpdateResult.Succeeded(
                    plan.UsedStableContent ? $"Using stable content. Reason: {plan.FailureReason}" : "No content download is required.");
            }

            HotUpdateResult confirmation = await ConfirmDownloadIfNeededAsync(context, plan, cancellationToken);
            if (!confirmation.IsSuccess)
            {
                return confirmation;
            }

            HotUpdateResult diskCheck = CheckDiskSpace(plan);
            if (!diskCheck.IsSuccess)
            {
                return HandleFinalFailure(context, plan, diskCheck.Message, diskCheck.Exception);
            }

            HotUpdateResult lockResult = await EnterGateAsync(cancellationToken);
            if (!lockResult.IsSuccess)
            {
                return lockResult;
            }

            try
            {
                return await DownloadWithRetryAsync(context, plan, cancellationToken);
            }
            finally
            {
                operationGate.Release();
            }
        }

        private async Task<HotUpdateResult> CalculateInternalAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            List<string> labels = CollectLabels(context);
            ContentDownloadPlan plan = CreatePlan(context, labels);
            context.DownloadPlan = plan;

            if (labels.Count == 0)
            {
                plan.CalculationCompleted = true;
                plan.DownloadCompleted = true;
                SetProgress(context, 0, 0, "No required download labels are configured.");
                return HotUpdateResult.Succeeded("No required download labels are configured.");
            }

            AsyncOperationHandle<long> handle = default;
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                List<object> keys = ToKeys(labels);
                // 强制选择非过时的 IEnumerable 重载，由 Addressables 去重共享依赖。
                handle = Addressables.GetDownloadSizeAsync((IEnumerable)keys);
                long totalBytes = await handle.Task;
                stopwatch.Stop();

                if (handle.Status != AsyncOperationStatus.Succeeded || totalBytes < 0)
                {
                    return HandleSizeFailure(
                        context,
                        plan,
                        CreateOperationException("GetDownloadSizeAsync", handle.OperationException),
                        stopwatch.ElapsedMilliseconds);
                }

                plan.TotalBytes = totalBytes;
                plan.CalculationCompleted = true;
                plan.PromptPolicy = ResolvePromptPolicy(totalBytes, context.Config.LargeUpdateThresholdBytes);
                context.DownloadSizeBytes = totalBytes;
                SetProgress(context, 0, totalBytes, $"Download size calculated: {totalBytes} bytes.");

                // 先提交成功结果，再响应取消，确保同一 Context 重试不会重复计算。
                if (cancellationToken.IsCancellationRequested)
                {
                    return Cancelled("Download size calculation completed after cancellation was requested.");
                }

                return HotUpdateResult.Succeeded(
                    $"Download size calculated in {stopwatch.ElapsedMilliseconds} ms: {totalBytes} bytes; policy={plan.PromptPolicy}.");
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return HandleSizeFailure(
                    context,
                    plan,
                    CreateOperationException("GetDownloadSizeAsync", exception),
                    stopwatch.ElapsedMilliseconds);
            }
            finally
            {
                AddressablesHandleUtility.Release(ref handle);
            }
        }

        private async Task<HotUpdateResult> DownloadWithRetryAsync(
            HotUpdateContext context,
            ContentDownloadPlan plan,
            CancellationToken cancellationToken)
        {
            int totalAttempts = Math.Max(1, context.Config.MaxRetryCount + 1);
            HotUpdateResult lastFailure = null;

            for (int attempt = 1; attempt <= totalAttempts; attempt++)
            {
                plan.AttemptCount = attempt;
                HotUpdateResult attemptResult = await DownloadOnceAsync(context, plan, attempt, cancellationToken);
                if (attemptResult.IsSuccess || attemptResult.ErrorCode == HotUpdateErrorCode.Cancelled)
                {
                    return attemptResult;
                }

                lastFailure = attemptResult;
                if (attempt < totalAttempts)
                {
                    try
                    {
                        // 递增退避降低弱网下的连续请求压力。
                        await Task.Delay(500 * attempt, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        return Cancelled("Content download retry was cancelled.");
                    }
                }
            }

            return HandleFinalFailure(
                context,
                plan,
                lastFailure?.Message ?? "Content download failed.",
                lastFailure?.Exception);
        }

        private async Task<HotUpdateResult> DownloadOnceAsync(
            HotUpdateContext context,
            ContentDownloadPlan plan,
            int attempt,
            CancellationToken cancellationToken)
        {
            AsyncOperationHandle handle = default;
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                List<object> keys = ToKeys(plan.Labels);
                handle = Addressables.DownloadDependenciesAsync(
                    (IEnumerable)keys,
                    Addressables.MergeMode.Union,
                    false);

                // Addressables 没有安全的强制取消下载 API；收到取消后仍等待当前操作收尾并释放句柄。
                while (!handle.IsDone)
                {
                    DownloadStatus status = handle.GetDownloadStatus();
                    SetProgress(context, status.DownloadedBytes, status.TotalBytes,
                        $"Downloading content, attempt {attempt}.");
                    await Task.Yield();
                }

                stopwatch.Stop();
                DownloadStatus finalStatus = handle.GetDownloadStatus();
                SetProgress(context, finalStatus.DownloadedBytes, finalStatus.TotalBytes,
                    $"Download attempt {attempt} completed.");

                if (handle.Status != AsyncOperationStatus.Succeeded)
                {
                    Exception exception = CreateOperationException(
                        "DownloadDependenciesAsync",
                        handle.OperationException);
                    return HotUpdateResult.Failed(
                        HotUpdateErrorCode.ContentDownloadFailed,
                        $"Download attempt {attempt} failed after {stopwatch.ElapsedMilliseconds} ms.",
                        exception);
                }

                plan.DownloadCompleted = true;
                SetProgress(context, plan.TotalBytes, plan.TotalBytes, "Content download completed.");

                // 下载已进入缓存，必须先提交完成状态，再向上层报告取消。
                if (cancellationToken.IsCancellationRequested)
                {
                    return Cancelled("Content download completed after cancellation was requested.");
                }

                return HotUpdateResult.Succeeded(
                    $"Content download completed in {stopwatch.ElapsedMilliseconds} ms on attempt {attempt}.");
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.ContentDownloadFailed,
                    $"Download attempt {attempt} threw an exception after {stopwatch.ElapsedMilliseconds} ms.",
                    CreateOperationException("DownloadDependenciesAsync", exception));
            }
            finally
            {
                AddressablesHandleUtility.Release(ref handle);
            }
        }

        private static ContentDownloadPlan CreatePlan(HotUpdateContext context, List<string> labels)
        {
            ContentDownloadPlan plan = new ContentDownloadPlan
            {
                FailurePolicy = context.ActiveManifest.MandatoryUpdate
                    ? DownloadFailurePolicy.BlockStartup
                    : DownloadFailurePolicy.UseStableContent
            };
            plan.Labels.AddRange(labels);
            return plan;
        }

        private static List<string> CollectLabels(HotUpdateContext context)
        {
            string[] configured = context.ActiveManifest.RequiredLabels;
            if (configured == null || configured.Length == 0)
            {
                configured = context.Config.RequiredLabels;
            }

            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            List<string> labels = new List<string>();
            if (configured == null)
            {
                return labels;
            }

            foreach (string label in configured)
            {
                string normalized = label?.Trim();
                if (!string.IsNullOrEmpty(normalized) && unique.Add(normalized))
                {
                    labels.Add(normalized);
                }
            }

            return labels;
        }

        private static List<object> ToKeys(IReadOnlyList<string> labels)
        {
            List<object> keys = new List<object>(labels.Count);
            foreach (string label in labels)
            {
                keys.Add(label);
            }

            return keys;
        }

        private static DownloadPromptPolicy ResolvePromptPolicy(long totalBytes, long largeUpdateThresholdBytes)
        {
            if (totalBytes <= 0)
            {
                return DownloadPromptPolicy.None;
            }

            return totalBytes > largeUpdateThresholdBytes
                ? DownloadPromptPolicy.RequireConfirmation
                : DownloadPromptPolicy.Silent;
        }

        private async Task<HotUpdateResult> ConfirmDownloadIfNeededAsync(
            HotUpdateContext context,
            ContentDownloadPlan plan,
            CancellationToken cancellationToken)
        {
            if (plan.PromptPolicy != DownloadPromptPolicy.RequireConfirmation)
            {
                plan.IsConfirmed = true;
                return HotUpdateResult.Succeeded();
            }

            if (!context.Config.AutoConfirmLargeDownloads)
            {
                TaskCompletionSource<bool> source;
                bool shouldRaiseEvent = false;
                lock (confirmationSync)
                {
                    if (confirmationSource == null)
                    {
                        confirmationSource = new TaskCompletionSource<bool>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                        shouldRaiseEvent = true;
                    }

                    source = confirmationSource;
                }

                if (shouldRaiseEvent)
                {
                    Action<ContentDownloadPlan> handler = ConfirmationRequired;
                    if (handler == null)
                    {
                        ClearConfirmation(source);
                        return HotUpdateResult.Failed(
                            HotUpdateErrorCode.ContentDownloadFailed,
                            "Large download requires confirmation, but no UI is subscribed.");
                    }

                    try
                    {
                        handler(plan);
                    }
                    catch (Exception exception)
                    {
                        ClearConfirmation(source);
                        return HotUpdateResult.Failed(
                            HotUpdateErrorCode.ContentDownloadFailed,
                            "Download confirmation UI threw an exception.",
                            exception);
                    }
                }

                try
                {
                    using (cancellationToken.Register(() => source.TrySetCanceled(cancellationToken)))
                    {
                        bool confirmed = await source.Task;
                        if (!confirmed)
                        {
                            return Cancelled("Large content download was cancelled by the user.");
                        }

                        plan.IsConfirmed = true;
                        context.Progress.Message = $"Large download confirmed: {plan.TotalBytes} bytes.";
                        context.NotifyProgressChanged();
                        return HotUpdateResult.Succeeded(context.Progress.Message);
                    }
                }
                catch (OperationCanceledException)
                {
                    return Cancelled("Large content download confirmation was cancelled.");
                }
                finally
                {
                    ClearConfirmation(source);
                }
            }

            // MVP 没有复杂 UI，使用可配置的自动确认模拟用户确认。
            plan.IsConfirmed = true;
            context.Progress.Message = $"Large download auto-confirmed: {plan.TotalBytes} bytes.";
            context.NotifyProgressChanged();
            return HotUpdateResult.Succeeded(context.Progress.Message);
        }

        private void ClearConfirmation(TaskCompletionSource<bool> source)
        {
            lock (confirmationSync)
            {
                if (ReferenceEquals(confirmationSource, source))
                {
                    confirmationSource = null;
                }
            }
        }

        private static HotUpdateResult CheckDiskSpace(ContentDownloadPlan plan)
        {
            Cache cache = Caching.currentCacheForWriting;
            if (cache.valid && cache.spaceFree >= 0 && plan.TotalBytes > cache.spaceFree)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.ContentDownloadFailed,
                    $"Insufficient cache space. Required={plan.TotalBytes}, available={cache.spaceFree}.");
            }

            return HotUpdateResult.Succeeded();
        }

        private static HotUpdateResult HandleSizeFailure(
            HotUpdateContext context,
            ContentDownloadPlan plan,
            Exception exception,
            long elapsedMilliseconds)
        {
            if (plan.FailurePolicy == DownloadFailurePolicy.BlockStartup)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.DownloadSizeCheckFailed,
                    $"Mandatory download size calculation failed after {elapsedMilliseconds} ms.",
                    exception);
            }

            plan.CalculationCompleted = true;
            plan.DownloadCompleted = true;
            plan.UsedStableContent = true;
            plan.FailureReason = exception.Message;
            context.DownloadSizeBytes = 0;
            SetProgress(context, 0, 0, "Download size check failed; using stable content.");
            return HotUpdateResult.Succeeded(
                $"Download size check failed; using stable content. Reason: {exception.Message}");
        }

        private static HotUpdateResult HandleFinalFailure(
            HotUpdateContext context,
            ContentDownloadPlan plan,
            string message,
            Exception exception)
        {
            if (plan.FailurePolicy == DownloadFailurePolicy.BlockStartup)
            {
                return HotUpdateResult.Failed(HotUpdateErrorCode.ContentDownloadFailed, message, exception);
            }

            plan.DownloadCompleted = true;
            plan.UsedStableContent = true;
            plan.FailureReason = message;
            SetProgress(context, 0, plan.TotalBytes, "Content download failed; using stable content.");
            return HotUpdateResult.Succeeded($"Content download failed; using stable content. Reason: {message}");
        }

        private HotUpdateResult ValidatePreconditions(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled("Content download operation was cancelled before it started.");
            }

            if (context?.Config == null || context.ActiveManifest == null)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.DownloadSizeCheckFailed,
                    "Validated config and active manifest are required before content download.");
            }

            if (addressablesService == null || !addressablesService.IsInitialized)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.DownloadSizeCheckFailed,
                    "Addressables must be initialized before content download.");
            }

            return HotUpdateResult.Succeeded();
        }

        private async Task<HotUpdateResult> EnterGateAsync(CancellationToken cancellationToken)
        {
            try
            {
                await operationGate.WaitAsync(cancellationToken);
                return HotUpdateResult.Succeeded();
            }
            catch (OperationCanceledException exception)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Content download was cancelled while waiting for the operation lock.",
                    exception);
            }
        }

        private static void SetProgress(
            HotUpdateContext context,
            long downloadedBytes,
            long totalBytes,
            string message)
        {
            context.Progress.DownloadedBytes = Math.Max(0, downloadedBytes);
            context.Progress.TotalBytes = Math.Max(0, totalBytes);
            context.Progress.NormalizedProgress = totalBytes > 0
                ? Math.Min(1f, (float)downloadedBytes / totalBytes)
                : 1f;
            context.Progress.Message = message;
            context.NotifyProgressChanged();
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

        private static HotUpdateResult Cancelled(string message)
        {
            return HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, message);
        }
    }
}
