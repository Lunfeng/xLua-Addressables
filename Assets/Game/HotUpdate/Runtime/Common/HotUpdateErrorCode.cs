namespace Game.HotUpdate
{
    public enum HotUpdateErrorCode
    {
        None = 0,
        Cancelled,
        InvalidConfiguration,
        ManifestLoadFailed,
        ManifestFetchFailed,
        IncompatibleVersion,
        AddressablesInitializeFailed,
        CatalogCheckFailed,
        CatalogUpdateFailed,
        DownloadSizeCheckFailed,
        ContentDownloadFailed,
        AssetServiceInitializeFailed,
        AssetLoadFailed,
        AssetInstantiateFailed,
        LuaPrepareFailed,
        LuaStartFailed,
        LuaRuntimeFailed,
        Unknown
    }
}
