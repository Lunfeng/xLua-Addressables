using System;

namespace Game.HotUpdate
{
    /// <summary>描述一个已加载 Lua 模块及其来源。</summary>
    public sealed class LuaModuleEntry
    {
        public LuaModuleEntry(string moduleName, string address, byte[] bytes)
        {
            ModuleName = moduleName ?? throw new ArgumentNullException(nameof(moduleName));
            Address = address ?? throw new ArgumentNullException(nameof(address));
            Bytes = bytes ?? throw new ArgumentNullException(nameof(bytes));
        }

        public string ModuleName { get; }
        public string Address { get; }
        public byte[] Bytes { get; }
    }
}

