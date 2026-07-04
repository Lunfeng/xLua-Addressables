using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Game.HotUpdate
{
    /// <summary>
    /// 检查并更新 Addressables Catalog。本服务不计算下载大小，也不下载 AssetBundle。
    /// </summary>
    public sealed class CatalogUpdateService : ICatalogUpdateService
    {
        private readonly IAddressablesService addressablesService;
        private readonly SemaphoreSlim operationGate = new SemaphoreSlim(1, 1);

        public CatalogUpdateService(IAddressablesService addressablesService)
        {
            this.addressablesService = addressablesService;
        }

        public string Name => nameof(CatalogUpdateService);

        public async Task<HotUpdateResult> CheckForUpdatesAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult precondition = ValidatePreconditions(context, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return precondition;
            }

            if (context.CatalogUpdatePlan?.CheckCompleted == true)
            {
                return HotUpdateResult.Succeeded("Catalog check already completed; cached plan reused.");
            }

            HotUpdateResult lockResult = await EnterGateAsync(cancellationToken);
            if (!lockResult.IsSuccess)
            {
                return lockResult;
            }

            try
            {
                // 双重检查避免并发调用在等待锁期间重复发起 Addressables 操作。
                if (context.CatalogUpdatePlan?.CheckCompleted == true)
                {
                    return HotUpdateResult.Succeeded("Catalog check already completed; cached plan reused.");
                }

                return await CheckInternalAsync(context, cancellationToken);
            }
            finally
            {
                operationGate.Release();
            }
        }

        public async Task<HotUpdateResult> UpdateCatalogsAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            HotUpdateResult precondition = ValidatePreconditions(context, cancellationToken);
            if (!precondition.IsSuccess)
            {
                return precondition;
            }

            CatalogUpdatePlan plan = context.CatalogUpdatePlan;
            if (plan == null || !plan.CheckCompleted)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.CatalogCheckFailed,
                    "Catalog update cannot start before a successful catalog check.");
            }

            if (plan.UpdateCompleted)
            {
                return HotUpdateResult.Succeeded("Catalog update already completed; cached result reused.");
            }

            if (!plan.RequiresUpdate)
            {
                plan.UpdateCompleted = true;
                context.CatalogUpdateResult = new CatalogUpdateResult
                {
                    UsedExistingCatalog = true
                };
                return HotUpdateResult.Succeeded(
                    plan.UseExistingCatalog
                        ? $"Using existing catalog. Reason: {plan.FallbackReason}"
                        : "No catalog update is available.");
            }

            HotUpdateResult lockResult = await EnterGateAsync(cancellationToken);
            if (!lockResult.IsSuccess)
            {
                return lockResult;
            }

            try
            {
                if (plan.UpdateCompleted)
                {
                    return HotUpdateResult.Succeeded("Catalog update already completed; cached result reused.");
                }

                return await UpdateInternalAsync(context, plan, cancellationToken);
            }
            finally
            {
                operationGate.Release();
            }
        }

        private async Task<HotUpdateResult> CheckInternalAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            AsyncOperationHandle<List<string>> handle = default;
            try
            {
                // 关闭自动释放，确保 await 后能够读取 Status、Result 和 OperationException。
                handle = Addressables.CheckForCatalogUpdates(false);
                List<string> catalogIds = await handle.Task;
                stopwatch.Stop();

                if (handle.Status != AsyncOperationStatus.Succeeded || catalogIds == null)
                {
                    return HandleCheckFailure(
                        context,
                        CreateOperationException("CheckForCatalogUpdates", handle.OperationException),
                        stopwatch.ElapsedMilliseconds);
                }

                CatalogUpdatePlan plan = new CatalogUpdatePlan
                {
                    CheckCompleted = true,
                    IsMandatory = context.ActiveManifest.MandatoryUpdate
                };
                plan.CatalogIds.AddRange(catalogIds);
                context.CatalogUpdatePlan = plan;

                // 先保存已完成的检查结果，再向调用方报告取消，避免同一 Context 重试时重复请求。
                if (cancellationToken.IsCancellationRequested)
                {
                    return Cancelled("Catalog check completed after cancellation was requested.");
                }

                return HotUpdateResult.Succeeded(
                    $"Catalog check completed in {stopwatch.ElapsedMilliseconds} ms; updates={catalogIds.Count}.");
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return HandleCheckFailure(
                    context,
                    CreateOperationException("CheckForCatalogUpdates", exception),
                    stopwatch.ElapsedMilliseconds);
            }
            finally
            {
                AddressablesHandleUtility.Release(ref handle);
            }
        }

        private async Task<HotUpdateResult> UpdateInternalAsync(
            HotUpdateContext context,
            CatalogUpdatePlan plan,
            CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            AsyncOperationHandle<List<IResourceLocator>> handle = default;
            try
            {
                // false 关闭自动释放；不启用 autoCleanBundleCache，缓存清理由后续下载模块统一管理。
                handle = Addressables.UpdateCatalogs(plan.CatalogIds, false);
                List<IResourceLocator> locators = await handle.Task;
                stopwatch.Stop();

                if (handle.Status != AsyncOperationStatus.Succeeded || locators == null)
                {
                    return HandleUpdateFailure(
                        context,
                        plan,
                        CreateOperationException("UpdateCatalogs", handle.OperationException),
                        stopwatch.ElapsedMilliseconds);
                }

                CatalogUpdateResult updateResult = new CatalogUpdateResult();
                updateResult.UpdatedCatalogIds.AddRange(plan.CatalogIds);
                updateResult.UpdatedLocators.AddRange(locators);
                context.CatalogUpdateResult = updateResult;
                plan.UpdateCompleted = true;

                // Addressables 已完成全局更新，必须先提交本地状态，再响应调用方取消。
                if (cancellationToken.IsCancellationRequested)
                {
                    return Cancelled("Catalog update completed after cancellation was requested.");
                }

                return HotUpdateResult.Succeeded(
                    $"Updated {locators.Count} catalog locator(s) in {stopwatch.ElapsedMilliseconds} ms.");
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return HandleUpdateFailure(
                    context,
                    plan,
                    CreateOperationException("UpdateCatalogs", exception),
                    stopwatch.ElapsedMilliseconds);
            }
            finally
            {
                AddressablesHandleUtility.Release(ref handle);
            }
        }

        private static HotUpdateResult HandleCheckFailure(
            HotUpdateContext context,
            Exception exception,
            long elapsedMilliseconds)
        {
            if (context.ActiveManifest.MandatoryUpdate)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.CatalogCheckFailed,
                    $"Mandatory catalog check failed after {elapsedMilliseconds} ms.",
                    exception);
            }

            // 非强更失败时保留当前 Locator，并创建一个已完成的回退计划供下一状态消费。
            context.CatalogUpdatePlan = new CatalogUpdatePlan
            {
                CheckCompleted = true,
                IsMandatory = false,
                UseExistingCatalog = true,
                FallbackReason = exception.Message
            };
            return HotUpdateResult.Succeeded(
                $"Catalog check failed; continuing with existing catalog. Reason: {exception.Message}");
        }

        private static HotUpdateResult HandleUpdateFailure(
            HotUpdateContext context,
            CatalogUpdatePlan plan,
            Exception exception,
            long elapsedMilliseconds)
        {
            if (plan.IsMandatory)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.CatalogUpdateFailed,
                    $"Mandatory catalog update failed after {elapsedMilliseconds} ms.",
                    exception);
            }

            plan.UseExistingCatalog = true;
            plan.UpdateCompleted = true;
            plan.FallbackReason = exception.Message;
            context.CatalogUpdateResult = new CatalogUpdateResult
            {
                UsedExistingCatalog = true
            };
            return HotUpdateResult.Succeeded(
                $"Catalog update failed; continuing with existing catalog. Reason: {exception.Message}");
        }

        private HotUpdateResult ValidatePreconditions(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled("Catalog operation was cancelled before it started.");
            }

            if (context?.ActiveManifest == null)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.CatalogCheckFailed,
                    "An active manifest is required before catalog operations.");
            }

            if (addressablesService == null || !addressablesService.IsInitialized)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.CatalogCheckFailed,
                    "Addressables must be initialized before catalog operations.");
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
                    "Catalog operation was cancelled while waiting for the operation lock.",
                    exception);
            }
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
