using System;

namespace Game.HotUpdate
{
    [Serializable]
    public sealed class HotUpdateManifest
    {
        public int SchemaVersion = 1;
        public string Channel = "dev";
        public string Platform = "WindowsEditor";
        public string AppVersion = "1.0.0";
        public string MinAppVersion = "1.0.0";
        public string MaxAppVersion = "1.0.x";
        public int ProtocolVersion = 1;
        public string ResVersion = "0.0.0";
        public string LuaVersion = "0.0.0";
        public string CatalogUrl = string.Empty;
        public bool MandatoryUpdate;
        public bool AllowOffline = true;
        public string EntryModule = "Main";
        public string[] RequiredLabels = { "lua-core", "game-core" };
        public long ContentSize;
        public string TimestampUtc = string.Empty;
        public string HashAlgorithm = "SHA256";
        public string Signature = string.Empty;
    }
}

