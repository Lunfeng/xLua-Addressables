using System;

namespace Game.HotUpdate
{
    [Serializable]
    public sealed class HotUpdateProgress
    {
        public HotUpdateStage Stage = HotUpdateStage.Idle;
        public float NormalizedProgress;
        public long DownloadedBytes;
        public long TotalBytes;
        public string Message = string.Empty;
    }
}

