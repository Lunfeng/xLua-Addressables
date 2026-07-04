using System;
using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 在外部 lowerCamelCase JSON 与项目内 C# 模型之间转换，并执行结构校验。
    /// </summary>
    public sealed class ManifestSerializer
    {
        private readonly VersionComparer versionComparer;

        public ManifestSerializer(VersionComparer versionComparer)
        {
            this.versionComparer = versionComparer;
        }

        public bool TryDeserialize(string json, out HotUpdateManifest manifest, out string error)
        {
            manifest = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Manifest JSON is empty.";
                return false;
            }

            try
            {
                ManifestDto dto = JsonUtility.FromJson<ManifestDto>(json);
                if (dto == null)
                {
                    error = "Manifest JSON could not be parsed.";
                    return false;
                }

                manifest = dto.ToManifest();
                return Validate(manifest, out error);
            }
            catch (Exception exception)
            {
                error = $"Manifest JSON parse failed: {exception.Message}";
                return false;
            }
        }

        public string Serialize(HotUpdateManifest manifest, bool prettyPrint = true)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            return JsonUtility.ToJson(ManifestDto.FromManifest(manifest), prettyPrint);
        }

        public bool Validate(HotUpdateManifest manifest, out string error)
        {
            error = string.Empty;
            if (manifest == null)
            {
                error = "Manifest is null.";
                return false;
            }

            if (manifest.SchemaVersion <= 0 || string.IsNullOrWhiteSpace(manifest.Channel) ||
                string.IsNullOrWhiteSpace(manifest.Platform))
            {
                error = "Manifest schemaVersion, channel, and platform are required.";
                return false;
            }

            if (!versionComparer.IsValidVersion(manifest.AppVersion, false) ||
                !versionComparer.IsValidVersion(manifest.MinAppVersion, false) ||
                !versionComparer.IsValidVersion(manifest.MaxAppVersion, true))
            {
                error = "Manifest appVersion range is invalid.";
                return false;
            }

            if (manifest.ProtocolVersion <= 0 || string.IsNullOrWhiteSpace(manifest.ResVersion) ||
                string.IsNullOrWhiteSpace(manifest.LuaVersion) || string.IsNullOrWhiteSpace(manifest.EntryModule))
            {
                error = "Manifest protocolVersion, resVersion, luaVersion, and entryModule are required.";
                return false;
            }

            return true;
        }

        [Serializable]
        private sealed class ManifestDto
        {
            public int schemaVersion;
            public string channel;
            public string platform;
            public string appVersion;
            public string minAppVersion;
            public string maxAppVersion;
            public int protocolVersion;
            public string resVersion;
            public string luaVersion;
            public string catalogUrl;
            public bool mandatoryUpdate;
            public bool allowOffline;
            public string entryModule;
            public string[] requiredLabels;
            public long contentSize;
            public string timestampUtc;
            public string hashAlgorithm;
            public string signature;

            public HotUpdateManifest ToManifest()
            {
                return new HotUpdateManifest
                {
                    SchemaVersion = schemaVersion,
                    Channel = channel,
                    Platform = platform,
                    AppVersion = appVersion,
                    MinAppVersion = minAppVersion,
                    MaxAppVersion = maxAppVersion,
                    ProtocolVersion = protocolVersion,
                    ResVersion = resVersion,
                    LuaVersion = luaVersion,
                    CatalogUrl = catalogUrl ?? string.Empty,
                    MandatoryUpdate = mandatoryUpdate,
                    AllowOffline = allowOffline,
                    EntryModule = entryModule,
                    RequiredLabels = requiredLabels ?? Array.Empty<string>(),
                    ContentSize = contentSize,
                    TimestampUtc = timestampUtc ?? string.Empty,
                    HashAlgorithm = hashAlgorithm ?? string.Empty,
                    Signature = signature ?? string.Empty
                };
            }

            public static ManifestDto FromManifest(HotUpdateManifest manifest)
            {
                return new ManifestDto
                {
                    schemaVersion = manifest.SchemaVersion,
                    channel = manifest.Channel,
                    platform = manifest.Platform,
                    appVersion = manifest.AppVersion,
                    minAppVersion = manifest.MinAppVersion,
                    maxAppVersion = manifest.MaxAppVersion,
                    protocolVersion = manifest.ProtocolVersion,
                    resVersion = manifest.ResVersion,
                    luaVersion = manifest.LuaVersion,
                    catalogUrl = manifest.CatalogUrl,
                    mandatoryUpdate = manifest.MandatoryUpdate,
                    allowOffline = manifest.AllowOffline,
                    entryModule = manifest.EntryModule,
                    requiredLabels = manifest.RequiredLabels,
                    contentSize = manifest.ContentSize,
                    timestampUtc = manifest.TimestampUtc,
                    hashAlgorithm = manifest.HashAlgorithm,
                    signature = manifest.Signature
                };
            }
        }
    }
}

