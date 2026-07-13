using System;
using System.Collections.Generic;
using XLua;

namespace Game.HotUpdate.Editor
{
    /// <summary>
    /// Android/iOS IL2CPP 构建前必须重新生成 xLua 包装代码和 link.xml。
    /// 这里只列出 Lua 可以直接访问的最小桥接表面，避免把整个运行时程序集暴露给 Lua。
    /// </summary>
    public static class HotUpdateXLuaGenConfig
    {
        [LuaCallCSharp]
        public static List<Type> LuaCallCSharp = new List<Type>
        {
            typeof(ILuaAssetBridge),
            typeof(LuaAssetBridge),
            typeof(LuaAssetResponse),
            typeof(LuaAssetKind),
            typeof(HotUpdateErrorCode)
        };
    }
}
