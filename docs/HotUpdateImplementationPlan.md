# 热更新框架后续实施计划

## 当前阶段

当前已完成 Bootstrap 状态机、数据契约、环境 Profile 系统、真实 Manifest 版本检查、Addressables 初始化和 Catalog 检查/更新。内容下载、资源服务和 Lua 执行仍为 Stub。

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

## 推荐实施顺序

1. 实现 `ContentDownloadService`：计算大小、静默/提示阈值、进度、重试和磁盘空间错误。
2. 实现 `LuaPackageService`：按 `lua-core` Label 异步加载 Lua `TextAsset` 并建立模块字节缓存。
3. 实现 `LuaService`：创建唯一 `LuaEnv`、注册同步 Loader、执行 `Main.lua` 并管理释放顺序。
4. 实现 `AssetService`：统一资源、Prefab、音频、图片、特效和场景的加载与释放。
5. 增加最小更新 UI：显示阶段、大小、进度、确认、重试和强更提示。
6. 增加 Editor 构建校验、Lua 导入、Addressables 分组、Manifest 生成和构建报告。
7. 维护 xLua 生成配置和 `link.xml`，完成 Android IL2CPP 真机验证。
8. 第二阶段支持 iOS、Manifest 正式签名和模块化异步 Lua 包。

## 每阶段验收原则

- 每次只用真实实现替换一个 Stub，状态机和上层接口保持不变。
- Development、Local Simulation、Remote CDN 使用同一启动流程。
- 新内容只有在关键资源校验通过且 Lua 入口成功后才标记为稳定版本。
- 不兼容版本必须升级 App；非强更失败才允许进入已验证缓存。
- 不把 CDN 凭据或签名私钥写入仓库。
