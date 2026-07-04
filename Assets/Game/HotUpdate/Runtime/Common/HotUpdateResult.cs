using System;

namespace Game.HotUpdate
{
    public sealed class HotUpdateResult
    {
        private HotUpdateResult(bool isSuccess, HotUpdateErrorCode errorCode, string message, Exception exception)
        {
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            Message = message ?? string.Empty;
            Exception = exception;
        }

        public bool IsSuccess { get; }
        public HotUpdateErrorCode ErrorCode { get; }
        public string Message { get; }
        public Exception Exception { get; }

        public static HotUpdateResult Succeeded(string message = "")
        {
            return new HotUpdateResult(true, HotUpdateErrorCode.None, message, null);
        }

        public static HotUpdateResult Failed(
            HotUpdateErrorCode errorCode,
            string message,
            Exception exception = null)
        {
            return new HotUpdateResult(false, errorCode, message, exception);
        }
    }
}

