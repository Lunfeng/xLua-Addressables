using System;

namespace Game.HotUpdate
{
    /// <summary>
    /// 为 Addressables 异常补充操作名称，日志无需依赖具体 OperationHandle 类型。
    /// </summary>
    public sealed class AddressablesOperationException : Exception
    {
        public AddressablesOperationException(string operationName, string message, Exception innerException = null)
            : base($"Addressables operation '{operationName}' failed: {message}", innerException)
        {
            OperationName = operationName;
        }

        public string OperationName { get; }
    }
}

