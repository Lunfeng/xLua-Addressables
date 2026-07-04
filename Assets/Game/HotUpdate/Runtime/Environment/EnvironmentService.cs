using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.HotUpdate
{
    /// <summary>
    /// 选择环境 Profile，解析平台 URL，并生成供所有运行时服务共享的只读配置引用。
    /// </summary>
    public sealed class EnvironmentService : IEnvironmentService
    {
        private readonly EnvironmentProfileCollection profiles;
        private readonly EnvironmentUrlResolver urlResolver;
        private readonly EnvironmentValidator validator;

        public EnvironmentService(EnvironmentProfileCollection profiles)
        {
            this.profiles = profiles;
            urlResolver = new EnvironmentUrlResolver();
            validator = new EnvironmentValidator();
        }

        public string Name => nameof(EnvironmentService);
        public HotUpdateConfig Config { get; private set; }

        public Task<HotUpdateResult> InitializeAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.Cancelled,
                    "Environment initialization was cancelled."));
            }

            if (profiles == null || !profiles.TryGetSelected(out HotUpdateEnvironmentProfile profile))
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.InvalidConfiguration,
                    "No profile matches the selected environment and run mode."));
            }

            if (!urlResolver.TryResolveManifestUrl(profile, out string manifestUrl, out string urlError))
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.InvalidConfiguration,
                    urlError));
            }

            Config = BuildConfig(profile, manifestUrl);
            HotUpdateResult validationResult = validator.Validate(profile, Config);
            if (!validationResult.IsSuccess)
            {
                Config = null;
                return Task.FromResult(validationResult);
            }

            string safeUrl = Config.RunMode == HotUpdateRunMode.Development
                ? "<builtin manifest>"
                : urlResolver.GetSafeUrlForLog(Config.ManifestUrl);
            return Task.FromResult(HotUpdateResult.Succeeded(
                $"Environment initialized: {Config.Environment}, mode: {Config.RunMode}, manifest: {safeUrl}"));
        }

        private static HotUpdateConfig BuildConfig(HotUpdateEnvironmentProfile profile, string manifestUrl)
        {
            // 创建独立对象和数组副本，避免后续服务意外修改 Inspector 中的 Profile。
            return new HotUpdateConfig
            {
                AppVersionOverride = profile.AppVersionOverride?.Trim() ?? string.Empty,
                ProtocolVersion = profile.ProtocolVersion,
                Environment = profile.Environment,
                RunMode = profile.RunMode,
                ManifestUrl = manifestUrl,
                LuaLabel = profile.LuaLabel?.Trim() ?? string.Empty,
                EntryModule = profile.EntryModule?.Trim() ?? string.Empty,
                RequiredLabels = profile.RequiredLabels == null
                    ? Array.Empty<string>()
                    : (string[])profile.RequiredLabels.Clone(),
                LargeUpdateThresholdBytes = profile.LargeUpdateThresholdBytes,
                AutoConfirmLargeDownloads = profile.AutoConfirmLargeDownloads,
                RequestTimeoutSeconds = profile.RequestTimeoutSeconds,
                MaxRetryCount = profile.MaxRetryCount,
                AllowOffline = profile.AllowOffline
            };
        }
    }
}
