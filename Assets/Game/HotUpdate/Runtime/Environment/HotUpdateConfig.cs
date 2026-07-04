using System;

namespace Game.HotUpdate
{
    [Serializable]
    public sealed class HotUpdateConfig
    {
        // 留空时使用 Application.version，便于正式包遵循 Player Settings 中的版本号。
        public string AppVersionOverride = string.Empty;
        public int ProtocolVersion = 1;
        public HotUpdateEnvironment Environment = HotUpdateEnvironment.Development;
        public HotUpdateRunMode RunMode = HotUpdateRunMode.Development;
        public string ManifestUrl = "http://localhost:8080/manifest.json";
        public string LuaLabel = "lua-core";
        public string EntryModule = "Main";
        public string[] RequiredLabels = { "lua-core", "game-core" };
        public long LargeUpdateThresholdBytes = 50L * 1024L * 1024L;
        public bool AutoConfirmLargeDownloads = true;
        public int RequestTimeoutSeconds = 15;
        public int MaxRetryCount = 3;
        public bool AllowOffline = true;
    }
}
