using System;
using XLua;

namespace Game.HotUpdate
{
    /// <summary>
    /// 持有 Main 模块返回的生命周期表和函数引用，确保释放顺序早于 LuaEnv.Dispose。
    /// </summary>
    public sealed class LuaEntryLifecycle : IDisposable
    {
        private LuaTable entryTable;
        private LuaFunction startFunction;
        private LuaFunction updateFunction;
        private LuaFunction shutdownFunction;

        public LuaEntryLifecycle(LuaTable entryTable)
        {
            this.entryTable = entryTable ?? throw new ArgumentNullException(nameof(entryTable));
            try
            {
                startFunction = entryTable.Get<string, LuaFunction>("Start");
                if (startFunction == null)
                {
                    throw new InvalidOperationException("Lua entry table must define Start().");
                }

                updateFunction = entryTable.Get<string, LuaFunction>("Update");
                shutdownFunction = entryTable.Get<string, LuaFunction>("Shutdown");
            }
            catch
            {
                // 构造失败时释放已经获取的函数引用，LuaTable 仍由调用方负责。
                shutdownFunction?.Dispose();
                shutdownFunction = null;
                updateFunction?.Dispose();
                updateFunction = null;
                startFunction?.Dispose();
                startFunction = null;
                this.entryTable = null;
                throw;
            }
        }

        public void Start()
        {
            startFunction.Call();
        }

        public void Update(float deltaTime)
        {
            updateFunction?.Call(deltaTime);
        }

        public void Shutdown()
        {
            shutdownFunction?.Call();
        }

        public void Dispose()
        {
            // LuaFunction 引用必须在 LuaTable 和 LuaEnv 之前释放。
            shutdownFunction?.Dispose();
            shutdownFunction = null;
            updateFunction?.Dispose();
            updateFunction = null;
            startFunction?.Dispose();
            startFunction = null;
            entryTable?.Dispose();
            entryTable = null;
        }
    }
}
