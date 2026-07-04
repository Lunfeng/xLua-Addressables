# 热更新框架后续实施计划

## 当前阶段

当前仅完成可编译的 Bootstrap 状态机、数据契约、服务接口和全成功 Stub。没有真实网络请求、Addressables 操作、Lua 执行或复杂 UI。

## 推荐实施顺序

1. 完善 `EnvironmentService`：实现 Development、Local Simulation、Remote CDN 配置选择，并隔离 `dev/staging/prod`。
2. 实现 `VersionService`：读取内置 Manifest、请求远端 Manifest、解析六段版本字段并执行兼容判断。
3. 实现 `AddressablesService`：调用 Addressables 初始化，集中管理操作句柄。
4. 实现 `CatalogUpdateService`：检查和更新 Catalog，支持非强更失败使用稳定缓存。
5. 实现 `ContentDownloadService`：计算大小、静默/提示阈值、进度、重试和磁盘空间错误。
6. 实现 `LuaPackageService`：按 `lua-core` Label 异步加载 Lua `TextAsset` 并建立模块字节缓存。
7. 实现 `LuaService`：创建唯一 `LuaEnv`、注册同步 Loader、执行 `Main.lua` 并管理释放顺序。
8. 实现 `AssetService`：统一资源、Prefab、音频、图片、特效和场景的加载与释放。
9. 增加最小更新 UI：显示阶段、大小、进度、确认、重试和强更提示。
10. 增加 Editor 构建校验、Lua 导入、Addressables 分组、Manifest 生成和构建报告。
11. 维护 xLua 生成配置和 `link.xml`，完成 Android IL2CPP 真机验证。
12. 第二阶段支持 iOS、Manifest 正式签名和模块化异步 Lua 包。

## 每阶段验收原则

- 每次只用真实实现替换一个 Stub，状态机和上层接口保持不变。
- Development、Local Simulation、Remote CDN 使用同一启动流程。
- 新内容只有在关键资源校验通过且 Lua 入口成功后才标记为稳定版本。
- 不兼容版本必须升级 App；非强更失败才允许进入已验证缓存。
- 不把 CDN 凭据或签名私钥写入仓库。

