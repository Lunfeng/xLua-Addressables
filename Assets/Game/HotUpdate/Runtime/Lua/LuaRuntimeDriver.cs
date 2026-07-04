using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>在 Unity 主线程驱动 Lua Update 和 LuaEnv.Tick。</summary>
    public sealed class LuaRuntimeDriver : MonoBehaviour
    {
        private ILuaService luaService;

        public void Bind(ILuaService service)
        {
            luaService = service;
            enabled = service != null;
        }

        public void Unbind()
        {
            enabled = false;
            luaService = null;
        }

        private void Update()
        {
            luaService?.Tick(Time.deltaTime);
        }
    }
}

