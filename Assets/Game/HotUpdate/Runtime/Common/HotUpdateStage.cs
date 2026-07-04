namespace Game.HotUpdate
{
    public enum HotUpdateStage
    {
        Idle = 0,
        Initialize,
        LoadBuiltinManifest,
        FetchRemoteManifest,
        CheckCompatibility,
        InitializeAddressables,
        CheckCatalog,
        UpdateCatalog,
        CalculateDownload,
        DownloadContent,
        PrepareLua,
        StartLua,
        Running,
        Failed
    }
}

