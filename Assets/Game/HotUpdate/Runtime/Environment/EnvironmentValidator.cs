using System;
using System.Collections.Generic;

namespace Game.HotUpdate
{
    /// <summary>
    /// 在启动流程最前面验证 Profile，阻止错误环境访问网络或污染缓存。
    /// </summary>
    public sealed class EnvironmentValidator
    {
        public HotUpdateResult Validate(HotUpdateEnvironmentProfile profile, HotUpdateConfig config)
        {
            if (profile == null || config == null)
            {
                return Invalid("Environment profile or resolved config is null.");
            }

            if (string.IsNullOrWhiteSpace(profile.Name) || config.ProtocolVersion <= 0 ||
                string.IsNullOrWhiteSpace(config.LuaLabel) || string.IsNullOrWhiteSpace(config.EntryModule))
            {
                return Invalid("Profile name, protocolVersion, LuaLabel, and EntryModule are required.");
            }

            if (config.RequestTimeoutSeconds <= 0 || config.MaxRetryCount < 0 ||
                config.LargeUpdateThresholdBytes < 0)
            {
                return Invalid("Timeout must be positive; retry count and update threshold cannot be negative.");
            }

            HotUpdateResult labelResult = ValidateLabels(config.RequiredLabels);
            if (!labelResult.IsSuccess)
            {
                return labelResult;
            }

            if (config.RunMode == HotUpdateRunMode.Development)
            {
                return HotUpdateResult.Succeeded("Development profile validated; external URL is optional.");
            }

            if (!Uri.TryCreate(config.ManifestUrl, UriKind.Absolute, out Uri uri))
            {
                return Invalid($"Manifest URL must be absolute: '{config.ManifestUrl}'.");
            }

            bool supportedScheme = uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps ||
                                   (config.RunMode == HotUpdateRunMode.LocalSimulation && uri.Scheme == Uri.UriSchemeFile);
            if (!supportedScheme)
            {
                return Invalid($"Manifest URL scheme '{uri.Scheme}' is not supported for {config.RunMode}.");
            }

            if (config.Environment == HotUpdateEnvironment.Production)
            {
                if (config.RunMode != HotUpdateRunMode.RemoteCdn || uri.Scheme != Uri.UriSchemeHttps)
                {
                    return Invalid("Production requires RemoteCdn mode and an HTTPS Manifest URL.");
                }

                if (uri.IsLoopback)
                {
                    return Invalid("Production Manifest URL cannot target localhost or a loopback address.");
                }
            }

            return HotUpdateResult.Succeeded("Environment profile validation passed.");
        }

        private static HotUpdateResult ValidateLabels(string[] labels)
        {
            if (labels == null || labels.Length == 0)
            {
                return Invalid("At least one required Addressables label must be configured.");
            }

            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string label in labels)
            {
                if (string.IsNullOrWhiteSpace(label) || !unique.Add(label))
                {
                    return Invalid("RequiredLabels cannot contain empty or duplicate values.");
                }
            }

            return HotUpdateResult.Succeeded();
        }

        private static HotUpdateResult Invalid(string message)
        {
            return HotUpdateResult.Failed(HotUpdateErrorCode.InvalidConfiguration, message);
        }
    }
}

