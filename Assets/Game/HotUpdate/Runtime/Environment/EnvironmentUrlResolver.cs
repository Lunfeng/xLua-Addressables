using System;
using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 解析平台相关 URL。当前只处理 Android 设备无法访问开发机 localhost 的差异。
    /// </summary>
    public sealed class EnvironmentUrlResolver
    {
        public bool TryResolveManifestUrl(
            HotUpdateEnvironmentProfile profile,
            out string resolvedUrl,
            out string error)
        {
            resolvedUrl = profile?.ManifestUrl?.Trim() ?? string.Empty;
            error = string.Empty;

            // Development 不请求外部 Manifest，因此允许 URL 为空。
            if (profile == null || profile.RunMode == HotUpdateRunMode.Development ||
                string.IsNullOrEmpty(resolvedUrl))
            {
                return true;
            }

            if (!Uri.TryCreate(resolvedUrl, UriKind.Absolute, out Uri uri))
            {
                error = $"Manifest URL is invalid: '{resolvedUrl}'.";
                return false;
            }

            bool isLocalhost = string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);
            if (Application.platform != RuntimePlatform.Android || !isLocalhost)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(profile.AndroidLocalHost))
            {
                error = "Android cannot use localhost for the development server. Configure AndroidLocalHost with the development machine LAN IP.";
                return false;
            }

            string androidHost = profile.AndroidLocalHost.Trim();
            if (Uri.CheckHostName(androidHost) == UriHostNameType.Unknown)
            {
                error = $"AndroidLocalHost is not a valid host name or IP address: '{androidHost}'.";
                return false;
            }

            // UriBuilder 只替换 Host，保留协议、端口、路径和查询参数。
            UriBuilder builder = new UriBuilder(uri) { Host = androidHost };
            resolvedUrl = builder.Uri.AbsoluteUri;
            return true;
        }

        public string GetSafeUrlForLog(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            {
                return "<not configured>";
            }

            // 日志去掉用户名、密码、查询参数和 fragment，避免未来 Token 被意外输出。
            UriBuilder safe = new UriBuilder(uri)
            {
                UserName = string.Empty,
                Password = string.Empty,
                Query = string.Empty,
                Fragment = string.Empty
            };
            return safe.Uri.AbsoluteUri;
        }
    }
}
