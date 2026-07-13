# 热更新框架后续实施计划

## 当前阶段

当前已完成 Bootstrap 状态机、数据契约、环境 Profile 系统、真实 Manifest 版本检查、Addressables 初始化、Catalog 检查/更新、内容下载、Lua 包缓存、xLua 执行闭环以及普通资源/Prefab 服务。

资源服务当前支持：

- 普通资源按 `(Address, Type)` 共用一个 Addressables Handle。
- 并发加载复用同一任务，成功调用各自增加引用计数。
- 引用归零后释放普通资源句柄。
- Prefab 每次实例化单独记录，并通过 `Addressables.ReleaseInstance` 释放。
- 取消发生在加载期间时，等待 Addressables 收尾后撤销本次引用。
- `ReleaseAll` 输出残留数量并清理全部资源和实例。
- 当前不包含场景加载，也未直接向 Lua 暴露泛型 API。

Lua 运行时当前支持：

- 创建并持有唯一 `LuaEnv`，重复启动保持幂等。
- 通过同步自定义 Loader 从 `LuaPackageCache` 返回模块字节。
- `require("Main")` 并要求入口返回生命周期表。
- 通过 `LuaRuntimeDriver` 每帧调用 `Main.Update(deltaTime)` 和 `LuaEnv.Tick()`。
- Update 异常只上报一次，之后停止继续调用 Lua Update。
- Shutdown 顺序为 Main.Shutdown → LuaFunction/LuaTable.Dispose → LuaEnv.Dispose → LuaPackageCache.Dispose。
- 使用 LuaFunction 而非 C# delegate，减少生成配置和回调残留风险。

Lua 包模块当前支持：

- 使用 ScriptedImporter 将 UTF-8 `.lua` 文件导入为 `TextAsset`。
- 按 `lua-core` Label 查询全部 `TextAsset` Resource Location。
- 根据 Address 生成稳定模块名，例如 `lua/framework/event` → `Framework.Event`。
- 并行启动 Addressables 加载，并保留模块到 Address 的映射。
- 校验空脚本、非法模块名、重复模块和缺失入口模块。
- 在 `LuaPackageCache` 中保存 `模块名 → byte[]`，并持有资产句柄。
- Label 或 `luaVersion` 变化时释放旧缓存；退出顺序为先关闭 LuaService，再释放 Lua 包。

内容下载模块当前支持：

- 对 Manifest 的 `requiredLabels` 去重并计算下载大小。
- 按阈值生成无需下载、静默下载或需要确认的计划。
- 大更新支持通过事件异步等待 UI 确认；`AutoConfirmLargeDownloads` 仍可用于无人值守环境。
- 使用 Unity Cache 可用空间进行下载前检查。
- 使用 `DownloadDependenciesAsync` 和 `GetDownloadStatus()` 更新字节进度。
- 网络/Provider 失败按配置次数递增退避重试。
- 强更失败阻止启动；非强更失败标记使用稳定内容。
- 所有大小计算和下载句柄均在完成后释放。

Catalog 模块当前支持：

- 使用 `CheckForCatalogUpdates(false)` 获取待更新 Catalog ID。
- 使用 `UpdateCatalogs(catalogIds, false)` 更新指定 Catalog。
- Check 与 Update 之间只传递 `CatalogUpdatePlan`，不跨阶段持有操作句柄。
- 并发调用通过异步锁串行化，完成状态和结果可重复使用。
- 非强更检查/更新失败时继续使用当前 Catalog。
- 强更检查/更新失败时返回失败并阻止启动。
- 保存更新后的 Locator 摘要，但不计算下载大小或下载 Bundle。

Addressables 初始化当前支持：

- 使用 `Addressables.InitializeAsync(false)` 执行真实初始化。
- 并发调用通过异步锁合并，完成结果会被缓存，重复调用保持幂等。
- 检查 Operation Status、Resource Locator 和 Operation Exception。
- 初始化句柄在读取结果后统一释放。
- 记录初始化耗时，并将失败映射为 `AddressablesInitializeFailed`。
- 不主动调用 Catalog 检查、Catalog 更新或内容下载 API。

环境模块当前支持：

- 通过 Environment + RunMode 选择 Development、Local Simulation、Staging CDN 或 Production CDN Profile。
- 将 Inspector Profile 解析为经过校验的运行时 `HotUpdateConfig`。
- Production 强制 Remote CDN + HTTPS，并拒绝 loopback 地址。
- Android 运行时将 localhost 替换为配置的开发机局域网 Host。
- 校验超时、重试次数、Lua 入口和 Addressables Labels。
- 日志自动移除 URL 用户信息、查询参数和 fragment。

本地模拟可将 `docs/Samples` 作为端口 8080 的静态目录，并使用其中的 `manifest.json` 验证 `UpdateContent` 决策。该 Manifest 仅用于 Editor 验收，不能发布到正式环境。

版本模块当前支持：

- 从 `StreamingAssets/HotUpdate/manifest.json` 加载首包 Manifest。
- Development 模式直接使用首包 Manifest。
- Local Simulation/Remote CDN 从配置 URL 读取 Manifest。
- App 版本范围、平台、环境 Channel 和协议版本检查。
- `resVersion`/`luaVersion` 更新决策。
- 请求失败时回退稳定缓存或首包 Manifest。
- Lua 入口成功后写入稳定 Manifest 缓存。

最小更新 UI 当前支持：

- 通过 Launcher 事件显示状态机阶段、下载大小、字节进度和失败信息。
- 大更新确认或取消会异步返回下载服务，不阻塞 Unity 主线程。
- 非强制升级失败允许重试；版本不兼容时只显示 App 升级提示。
- MVP 使用 IMGUI，避免引入 Canvas、Prefab 或额外 UI 包。
- UI 只发送用户意图，不直接依赖 Addressables 或 xLua。

Lua 资源桥接当前支持：

- 通过全局 `Assets` 对象向 Lua 暴露 Sprite、AudioClip 和 Prefab 实例加载。
- 使用请求 ID 和一次性 Lua 回调，不向 Lua 暴露泛型、`Task` 或 Addressables Handle。
- 成功请求返回所有权 Handle；Lua 可显式释放，Lua 运行时关闭时统一兜底释放。
- 未完成请求会随 Lua 运行时取消，回调在 `LuaEnv` 销毁前释放。
- xLua 生成配置只包含桥接接口、实现、结果、资源种类和错误码。

## 推荐实施顺序

1. 增加 Editor 构建校验、Lua Address/Label 自动收集、Manifest 生成和构建报告。
2. 扩展 AssetService 场景加载，并明确场景句柄所有权。
3. 将 MVP IMGUI 替换为正式项目 UI，并补充安全区、国际化和无障碍适配。
4. 完成 Android IL2CPP 真机验证和 `link.xml` 校验。
5. 第二阶段支持 iOS、Manifest 正式签名和模块化异步 Lua 包。

## 每阶段验收原则

- 每次只用真实实现替换一个 Stub，状态机和上层接口保持不变。
- Development、Local Simulation、Remote CDN 使用同一启动流程。
- 新内容只有在关键资源校验通过且 Lua 入口成功后才标记为稳定版本。
- 不兼容版本必须升级 App；非强更失败才允许进入已验证缓存。
- 不把 CDN 凭据或签名私钥写入仓库。
