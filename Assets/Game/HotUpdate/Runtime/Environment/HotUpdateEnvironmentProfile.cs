using System;

namespace Game.HotUpdate
{
    /// <summary>
    /// Inspector 中可编辑的一套环境配置。运行时会将它解析成 HotUpdateConfig。
    /// </summary>
    [Serializable]
    public sealed class HotUpdateEnvironmentProfile
    {
        public string Name = "Development";
        public HotUpdateEnvironment Environment = HotUpdateEnvironment.Development;
        public HotUpdateRunMode RunMode = HotUpdateRunMode.Development;
        public string ManifestUrl = "http://localhost:8080/manifest.json";

        // Android 设备中的 localhost 指向设备自身；本字段用于替换为开发机局域网 IP。
        public string AndroidLocalHost = string.Empty;

        public string AppVersionOverride = string.Empty;
        public int ProtocolVersion = 1;
        public string LuaLabel = "lua-core";
        public string EntryModule = "Main";
        public string[] RequiredLabels = { "lua-core", "game-core" };
        public long LargeUpdateThresholdBytes = 50L * 1024L * 1024L;
        // 当前没有复杂 UI；开启后大更新会记录确认日志并继续下载。
        public bool AutoConfirmLargeDownloads = true;
        public int RequestTimeoutSeconds = 15;
        public int MaxRetryCount = 3;
        public bool AllowOffline = true;
    }
}
