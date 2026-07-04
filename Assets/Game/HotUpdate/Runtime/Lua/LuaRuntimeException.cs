using System;

namespace Game.HotUpdate
{
    /// <summary>为 Lua 运行异常补充生命周期操作和模块名。</summary>
    public sealed class LuaRuntimeException : Exception
    {
        public LuaRuntimeException(string operation, string moduleName, Exception innerException)
            : base($"Lua operation '{operation}' failed for module '{moduleName}': {innerException?.Message}", innerException)
        {
            Operation = operation ?? string.Empty;
            ModuleName = moduleName ?? string.Empty;
        }

        public string Operation { get; }
        public string ModuleName { get; }
    }
}

