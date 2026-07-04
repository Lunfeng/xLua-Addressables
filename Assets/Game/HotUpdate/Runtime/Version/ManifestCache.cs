using System;
using System.IO;
using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 在 persistentDataPath 中保存最后一次完成启动验证的稳定 Manifest。
    /// </summary>
    public sealed class ManifestCache
    {
        private const string CacheFileName = "stable-manifest.json";
        private readonly ManifestSerializer serializer;

        public ManifestCache(ManifestSerializer serializer)
        {
            this.serializer = serializer;
        }

        public ManifestLoadResult LoadStable(HotUpdateConfig config)
        {
            string path = GetCachePath(config);
            if (!File.Exists(path))
            {
                return new ManifestLoadResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    $"Stable manifest cache does not exist: {path}"));
            }

            try
            {
                string json = File.ReadAllText(path);
                if (!serializer.TryDeserialize(json, out HotUpdateManifest manifest, out string error))
                {
                    return new ManifestLoadResult(HotUpdateResult.Failed(
                        HotUpdateErrorCode.ManifestLoadFailed,
                        $"Stable manifest cache is invalid: {error}"));
                }

                return new ManifestLoadResult(HotUpdateResult.Succeeded("Stable manifest cache loaded."), manifest);
            }
            catch (Exception exception)
            {
                return new ManifestLoadResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    "Failed to read stable manifest cache.",
                    exception));
            }
        }

        public HotUpdateResult SaveStable(HotUpdateConfig config, HotUpdateManifest manifest)
        {
            if (!serializer.Validate(manifest, out string validationError))
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    $"Stable manifest was not saved: {validationError}");
            }

            string path = GetCachePath(config);
            string temporaryPath = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temporaryPath, serializer.Serialize(manifest));

                // 临时文件写完后再替换，避免进程中断留下半份 JSON。
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temporaryPath, path);
                return HotUpdateResult.Succeeded($"Stable manifest cache saved: {path}");
            }
            catch (Exception exception)
            {
                return HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    "Failed to save stable manifest cache.",
                    exception);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        private static string GetCachePath(HotUpdateConfig config)
        {
            // 环境与平台进入路径，防止 dev/staging/prod 或跨平台缓存互相污染。
            return Path.Combine(
                Application.persistentDataPath,
                "HotUpdate",
                config.Environment.ToString(),
                Application.platform.ToString(),
                CacheFileName);
        }
    }
}
