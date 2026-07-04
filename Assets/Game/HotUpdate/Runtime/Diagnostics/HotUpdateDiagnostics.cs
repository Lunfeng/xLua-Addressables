using System;
using UnityEngine;

namespace Game.HotUpdate
{
    public sealed class HotUpdateDiagnostics : IHotUpdateDiagnostics
    {
        private const string Prefix = "[HotUpdate]";

        public string Name => nameof(HotUpdateDiagnostics);

        public void LogStage(HotUpdateStage stage)
        {
            Debug.Log($"{Prefix} Stage: {stage}");
        }

        public void LogInfo(string message)
        {
            Debug.Log($"{Prefix} {message}");
        }

        public void LogWarning(string message)
        {
            Debug.LogWarning($"{Prefix} {message}");
        }

        public void LogError(HotUpdateErrorCode errorCode, string message, Exception exception = null)
        {
            Debug.LogError($"{Prefix} Error {errorCode}: {message}\n{exception}");
        }
    }
}

