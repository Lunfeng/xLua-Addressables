using System;
using XLua;

namespace Game.HotUpdate
{
    /// <summary>向 Lua 暴露的非泛型资源入口；Lua 不接触 Task 或 Addressables Handle。</summary>
    public interface ILuaAssetBridge : IDisposable
    {
        long LoadSprite(string address, LuaFunction callback);
        long LoadAudioClip(string address, LuaFunction callback);
        long Instantiate(string address, LuaFunction callback);
        bool IsLoaded(long handleId);
        bool Release(long handleId);
        void ReleaseAll();
    }
}
