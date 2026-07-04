using System;

namespace Game.HotUpdate
{
    public interface IHotUpdateDiagnostics : IHotUpdateService
    {
        void LogStage(HotUpdateStage stage);
        void LogInfo(string message);
        void LogWarning(string message);
        void LogError(HotUpdateErrorCode errorCode, string message, Exception exception = null);
    }
}

