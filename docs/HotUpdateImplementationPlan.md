# 热更新框架后续实施计划

## 当前阶段

当前已完成 Bootstrap 状态机、数据契约、环境 Profile 系统和真实 Manifest 版本检查。Addressables、内容下载、资源服务和 Lua 执行仍为 Stub。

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

1. 实现 `AddressablesService`：调用 Addressables 初始化，集中管理操作句柄。
2. 实现 `CatalogUpdateService`：检查和更新 Catalog，支持非强更失败使用稳定缓存。
3. 实现 `ContentDownloadService`：计算大小、静默/提示阈值、进度、重试和磁盘空间错误。
4. 实现 `LuaPackageService`：按 `lua-core` Label 异步加载 Lua `TextAsset` 并建立模块字节缓存。
5. 实现 `LuaService`：创建唯一 `LuaEnv`、注册同步 Loader、执行 `Main.lua` 并管理释放顺序。
6. 实现 `AssetService`：统一资源、Prefab、音频、图片、特效和场景的加载与释放。
7. 增加最小更新 UI：显示阶段、大小、进度、确认、重试和强更提示。
8. 增加 Editor 构建校验、Lua 导入、Addressables 分组、Manifest 生成和构建报告。
9. 维护 xLua 生成配置和 `link.xml`，完成 Android IL2CPP 真机验证。
10. 第二阶段支持 iOS、Manifest 正式签名和模块化异步 Lua 包。

## 每阶段验收原则

- 每次只用真实实现替换一个 Stub，状态机和上层接口保持不变。
- Development、Local Simulation、Remote CDN 使用同一启动流程。
- 新内容只有在关键资源校验通过且 Lua 入口成功后才标记为稳定版本。
- 不兼容版本必须升级 App；非强更失败才允许进入已验证缓存。
- 不把 CDN 凭据或签名私钥写入仓库。
