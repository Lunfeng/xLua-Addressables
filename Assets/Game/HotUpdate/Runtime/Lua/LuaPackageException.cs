using System;

namespace Game.HotUpdate
{
    /// <summary>为 Lua 包校验错误补充 Address 和模块名上下文。</summary>
    public sealed class LuaPackageException : Exception
    {
        public LuaPackageException(string message, string address = "", string moduleName = "", Exception innerException = null)
            : base(message, innerException)
        {
            Address = address ?? string.Empty;
            ModuleName = moduleName ?? string.Empty;
        }

        public string Address { get; }
        public string ModuleName { get; }
    }
}

