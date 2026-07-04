using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Game.HotUpdate
{
    /// <summary>
    /// 从 StreamingAssets、本地地址或 HTTP(S) 地址读取 Manifest；不负责版本决策。
    /// </summary>
    public sealed class ManifestProvider
    {
        private const string BuiltinRelativePath = "HotUpdate/manifest.json";
        private readonly ManifestSerializer serializer;

        public ManifestProvider(ManifestSerializer serializer)
        {
            this.serializer = serializer;
        }

        public Task<ManifestLoadResult> LoadBuiltinAsync(int timeoutSeconds, CancellationToken cancellationToken)
        {
            string path = Path.Combine(Application.streamingAssetsPath, BuiltinRelativePath);
            return LoadAsync(path, timeoutSeconds, HotUpdateErrorCode.ManifestLoadFailed, cancellationToken);
        }

        public Task<ManifestLoadResult> LoadExternalAsync(
            string location,
            int timeoutSeconds,
            CancellationToken cancellationToken)
        {
            return LoadAsync(location, timeoutSeconds, HotUpdateErrorCode.ManifestFetchFailed, cancellationToken);
        }

        private async Task<ManifestLoadResult> LoadAsync(
            string location,
            int timeoutSeconds,
            HotUpdateErrorCode errorCode,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(location))
            {
                return Failed(errorCode, "Manifest location is empty.");
            }

            string requestLocation;
            try
            {
                requestLocation = NormalizeLocation(location);
            }
            catch (Exception exception)
            {
                return Failed(errorCode, $"Invalid manifest location '{location}'.", exception);
            }

            using (UnityWebRequest request = UnityWebRequest.Get(requestLocation))
            using (cancellationToken.Register(request.Abort))
            {
                request.timeout = Math.Max(1, timeoutSeconds);
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return Failed(HotUpdateErrorCode.Cancelled, "Manifest request was cancelled.");
                    }

                    await Task.Yield();
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    return Failed(HotUpdateErrorCode.Cancelled, "Manifest request was cancelled.");
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    return Failed(errorCode,
                        $"Manifest request failed ({request.responseCode}): {request.error}");
                }

                if (!serializer.TryDeserialize(request.downloadHandler.text, out HotUpdateManifest manifest, out string error))
                {
                    return Failed(errorCode, error);
                }

                return new ManifestLoadResult(HotUpdateResult.Succeeded($"Manifest loaded from {requestLocation}."), manifest);
            }
        }

        private static string NormalizeLocation(string location)
        {
            // Android StreamingAssets 使用 jar:file URI，HTTP 和 file URI 也可直接交给 UnityWebRequest。
            if (location.Contains("://") || location.StartsWith("jar:", StringComparison.OrdinalIgnoreCase))
            {
                return location;
            }

            return new Uri(Path.GetFullPath(location)).AbsoluteUri;
        }

        private static ManifestLoadResult Failed(
            HotUpdateErrorCode errorCode,
            string message,
            Exception exception = null)
        {
            return new ManifestLoadResult(HotUpdateResult.Failed(errorCode, message, exception));
        }
    }
}

