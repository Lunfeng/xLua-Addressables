# xLua + Addressables 热更新框架开发规则

## 项目定位

- 项目使用 Unity 2022.3、xLua 2.1.16 与 Addressables 1.22.3。
- MVP 支持 Windows Editor 与 Android；第二阶段支持 iOS；暂不支持 WebGL。
- Addressables 负责资源和 Lua 文件下发，xLua 负责逻辑热更新。

## 目录约束

- 运行时代码：`Assets/Game/HotUpdate/Runtime`
- 编辑器工具：`Assets/Game/HotUpdate/Editor`
- Lua 脚本：`Assets/Game/HotUpdate/Lua`
- 框架文档：`Docs`
- 不移动或删除 `Assets/XLua`。

## 修改规则

- 每次修改前先说明计划。
- 每次修改后列出改动文件、验证方式和潜在风险。
- 不大范围重构无关代码。
- 不修改 `ProjectSettings`，除非任务明确要求。
- 第一阶段继续使用 `Assembly-CSharp`，不创建 asmdef。
- 不启用 xLua Hotfix，不支持热更新新增 C# 类型或原生插件。
- 不引入额外第三方库，除非先说明必要性并获得确认。
- 不把平台密钥、CDN 密钥、私有 Token 或签名私钥写入仓库。

## 代码规范

- 命名空间统一使用 `Game.HotUpdate` 及其子命名空间。
- 依赖通过构造函数或明确参数传入，避免运行时反射和全局查找。
- Addressables、下载、Lua、版本和诊断能力通过接口隔离。
- 异步接口接受 `CancellationToken`，结果统一使用 `HotUpdateResult`。
- Addressables 句柄必须有明确所有者并对称释放。
- 避免魔法字符串；Address、Label、入口模块和配置键集中定义。
- 日志必须包含热更新阶段，异常必须保留原始异常信息。

## 发布约束

- `dev`、`staging`、`prod` 的 Manifest、Catalog、Bundle 和缓存空间必须隔离。
- 正式环境只使用 HTTPS CDN；凭据由外部 CI/CD 管理。
- xLua Examples/Tutorial 不进入正式编译和正式包。
- Android/iOS 发布前必须执行 IL2CPP 真机验证，并维护 xLua 生成配置与 `link.xml`。

