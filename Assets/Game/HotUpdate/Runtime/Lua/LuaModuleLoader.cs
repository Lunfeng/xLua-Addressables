using System.Collections.Generic;

namespace Game.HotUpdate
{
    /// <summary>将 xLua 的同步 require 请求映射到预加载的 LuaPackageCache。</summary>
    public sealed class LuaModuleLoader
    {
        private readonly LuaPackageCache cache;
        private readonly LuaModuleNameResolver resolver;
        private readonly IHotUpdateDiagnostics diagnostics;
        private readonly HashSet<string> reportedMissingModules = new HashSet<string>();

        public LuaModuleLoader(
            LuaPackageCache cache,
            LuaModuleNameResolver resolver,
            IHotUpdateDiagnostics diagnostics)
        {
            this.cache = cache;
            this.resolver = resolver;
            this.diagnostics = diagnostics;
        }

        public byte[] Load(ref string filepath)
        {
            string requestedPath = filepath ?? string.Empty;
            string moduleName = resolver.NormalizeRequestedModule(requestedPath);
            if (!string.IsNullOrEmpty(moduleName) && cache.Modules.TryGetValue(moduleName, out LuaModuleEntry entry))
            {
                // 返回实际 Address 作为 chunk 来源，Lua 堆栈能够定位到 Addressables 资源。
                filepath = entry.Address;
                return entry.Bytes;
            }

            // 返回 null 允许 Lua 继续尝试其他 searcher；同一缺失模块只记录一次。
            if (reportedMissingModules.Add(requestedPath))
            {
                diagnostics.LogWarning($"Lua module was not found in hot-update cache: {requestedPath}");
            }

            return null;
        }
    }
}
