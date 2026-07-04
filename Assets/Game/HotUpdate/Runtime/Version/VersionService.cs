using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 负责选择 Manifest 来源、执行兼容判断，并在完整启动成功后提交稳定版本。
    /// </summary>
    public sealed class VersionService : IVersionService
    {
        private readonly VersionComparer versionComparer;
        private readonly ManifestSerializer serializer;
        private readonly ManifestProvider provider;
        private readonly ManifestCache cache;

        public VersionService()
        {
            versionComparer = new VersionComparer();
            serializer = new ManifestSerializer(versionComparer);
            provider = new ManifestProvider(serializer);
            cache = new ManifestCache(serializer);
        }

        public string Name => nameof(VersionService);

        public async Task<HotUpdateResult> LoadBuiltinManifestAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            ManifestLoadResult loadResult = await provider.LoadBuiltinAsync(
                context.Config.RequestTimeoutSeconds,
                cancellationToken);

            if (!loadResult.IsSuccess)
            {
                return loadResult.Result;
            }

            context.BuiltinManifest = loadResult.Manifest;
            context.ActiveManifest = loadResult.Manifest;
            return HotUpdateResult.Succeeded("Builtin manifest loaded from StreamingAssets.");
        }

        public async Task<HotUpdateResult> FetchRemoteManifestAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            // Development 直接使用首包 Manifest，不产生网络请求。
            if (context.Config.RunMode == HotUpdateRunMode.Development)
            {
                context.ActiveManifest = context.BuiltinManifest;
                return HotUpdateResult.Succeeded("Development mode uses the builtin manifest.");
            }

            ManifestLoadResult lastResult = null;
            int attemptCount = Math.Max(1, context.Config.MaxRetryCount + 1);
            for (int attempt = 1; attempt <= attemptCount; attempt++)
            {
                lastResult = await provider.LoadExternalAsync(
                    context.Config.ManifestUrl,
                    context.Config.RequestTimeoutSeconds,
                    cancellationToken);

                if (lastResult.IsSuccess)
                {
                    context.RemoteManifest = lastResult.Manifest;
                    context.ActiveManifest = lastResult.Manifest;
                    context.UsedFallbackManifest = false;
                    return HotUpdateResult.Succeeded($"External manifest loaded on attempt {attempt}.");
                }

                if (lastResult.Result.ErrorCode == HotUpdateErrorCode.Cancelled)
                {
                    return lastResult.Result;
                }

                if (attempt < attemptCount)
                {
                    // 简单递增退避；网络层增强阶段可以替换为可配置的指数退避。
                    await Task.Delay(250 * attempt, cancellationToken);
                }
            }

            return TryUseFallback(context, lastResult?.Result);
        }

        public Task<HotUpdateResult> CheckCompatibilityAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(Cancelled());
            }

            HotUpdateManifest active = context.ActiveManifest;
            if (!serializer.Validate(active, out string validationError))
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    validationError));
            }

            if (!IsPlatformCompatible(active.Platform))
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.IncompatibleVersion,
                    $"Manifest platform '{active.Platform}' does not match '{Application.platform}'."));
            }

            if (context.RemoteManifest == active && !IsChannelCompatible(context.Config.Environment, active.Channel))
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.IncompatibleVersion,
                    $"Manifest channel '{active.Channel}' does not match environment '{context.Config.Environment}'."));
            }

            if (context.Config.RunMode != HotUpdateRunMode.Development && string.IsNullOrWhiteSpace(active.CatalogUrl))
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    "External manifest catalogUrl is required."));
            }

            string currentAppVersion = string.IsNullOrWhiteSpace(context.Config.AppVersionOverride)
                ? Application.version
                : context.Config.AppVersionOverride;

            if (!versionComparer.IsInRange(
                    currentAppVersion,
                    active.MinAppVersion,
                    active.MaxAppVersion,
                    out string versionError))
            {
                string message = string.IsNullOrEmpty(versionError)
                    ? $"App {currentAppVersion} is outside supported range {active.MinAppVersion} - {active.MaxAppVersion}."
                    : versionError;
                return Task.FromResult(SetForceAppUpdate(context, currentAppVersion, message));
            }

            if (active.ProtocolVersion != context.Config.ProtocolVersion)
            {
                return Task.FromResult(SetForceAppUpdate(
                    context,
                    currentAppVersion,
                    $"Protocol {context.Config.ProtocolVersion} is incompatible with required protocol {active.ProtocolVersion}."));
            }

            VersionCheckResult checkResult = BuildDecision(context, currentAppVersion);
            context.VersionCheckResult = checkResult;
            return Task.FromResult(HotUpdateResult.Succeeded(checkResult.Message));
        }

        public Task<HotUpdateResult> CommitStableManifestAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(Cancelled());
            }

            if (context.ActiveManifest == null)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    "Cannot commit a null active manifest."));
            }

            // 该方法只在 Lua 入口成功后调用，避免把“下载完成但无法启动”的版本标为稳定。
            return Task.FromResult(cache.SaveStable(context.Config, context.ActiveManifest));
        }

        private HotUpdateResult TryUseFallback(HotUpdateContext context, HotUpdateResult fetchFailure)
        {
            bool fallbackAllowed = context.Config.AllowOffline &&
                                   context.BuiltinManifest != null &&
                                   !context.BuiltinManifest.MandatoryUpdate;
            if (!fallbackAllowed)
            {
                return fetchFailure ?? HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestFetchFailed,
                    "External manifest fetch failed and fallback is disabled.");
            }

            ManifestLoadResult cached = cache.LoadStable(context.Config);
            context.ActiveManifest = cached.IsSuccess ? cached.Manifest : context.BuiltinManifest;
            context.UsedFallbackManifest = true;

            string source = cached.IsSuccess ? "stable cache" : "builtin manifest";
            return HotUpdateResult.Succeeded(
                $"External manifest fetch failed; using {source}. Original error: {fetchFailure?.Message}");
        }

        private VersionCheckResult BuildDecision(HotUpdateContext context, string currentAppVersion)
        {
            HotUpdateManifest baseline = context.BuiltinManifest;
            HotUpdateManifest active = context.ActiveManifest;
            bool resourceChanged = baseline != null &&
                                   !string.Equals(baseline.ResVersion, active.ResVersion, StringComparison.Ordinal);
            bool luaChanged = baseline != null &&
                              !string.Equals(baseline.LuaVersion, active.LuaVersion, StringComparison.Ordinal);

            VersionDecision decision;
            if (context.UsedFallbackManifest)
            {
                decision = VersionDecision.UseStableFallback;
            }
            else if (resourceChanged || luaChanged)
            {
                decision = active.MandatoryUpdate
                    ? VersionDecision.MandatoryContentUpdate
                    : VersionDecision.UpdateContent;
            }
            else
            {
                decision = VersionDecision.Continue;
            }

            return new VersionCheckResult
            {
                Decision = decision,
                CurrentAppVersion = currentAppVersion,
                ResourceChanged = resourceChanged,
                LuaChanged = luaChanged,
                Message = $"Version decision: {decision}; resChanged={resourceChanged}; luaChanged={luaChanged}."
            };
        }

        private static HotUpdateResult SetForceAppUpdate(
            HotUpdateContext context,
            string currentAppVersion,
            string message)
        {
            context.VersionCheckResult = new VersionCheckResult
            {
                Decision = VersionDecision.ForceAppUpdate,
                CurrentAppVersion = currentAppVersion,
                Message = message
            };
            return HotUpdateResult.Failed(HotUpdateErrorCode.IncompatibleVersion, message);
        }

        private static bool IsPlatformCompatible(string manifestPlatform)
        {
            return string.Equals(manifestPlatform, "Any", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(manifestPlatform, Application.platform.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsChannelCompatible(HotUpdateEnvironment environment, string channel)
        {
            string expected;
            switch (environment)
            {
                case HotUpdateEnvironment.Development:
                    expected = "dev";
                    break;
                case HotUpdateEnvironment.Production:
                    expected = "prod";
                    break;
                default:
                    expected = "staging";
                    break;
            }

            return string.Equals(expected, channel, StringComparison.OrdinalIgnoreCase);
        }

        private static HotUpdateResult Cancelled()
        {
            return HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Version operation was cancelled.");
        }
    }
}
