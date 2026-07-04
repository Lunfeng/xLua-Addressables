# xLua + Addressables 热更新框架架构设计

## 1. 目标与项目基线

本框架使用 Addressables 下载资源和 Lua 文件，使用 xLua 执行热更新逻辑，并统一支持开发环境、本地模拟和远程 CDN 三种模式。

当前项目基线：

- Unity 2022.3.58f1
- xLua 2.1.16，源码位于 `Assets/XLua`
- Addressables 1.22.3 已安装，尚未创建 Addressables Settings
- 尚无业务启动场景及 `Assets/Game/HotUpdate` 目录
- 项目没有 asmdef，当前代码位于默认编译域

设计边界：

- Addressables 负责 Catalog、AssetBundle、资源和 Lua 文件的下载与缓存。
- xLua 负责 Lua 虚拟机、模块加载、C#/Lua 交互和逻辑热更新。
- Bootstrap 负责流程编排，不承载具体下载或游戏业务。
- Lua 业务通过统一的 C# 资源服务访问 Addressables。
- 首期不引入额外第三方库，不启用复杂的 C# Hotfix 注入。

### 1.1 已确认的项目约束

| 主题 | 已确认决策 |
| --- | --- |
| 平台 | MVP 支持 Windows Editor 与 Android；第二阶段支持 iOS；暂不支持 WebGL |
| 热更新范围 | 支持 Lua、配置、资源、Prefab、音频、图片和特效 |
| 非热更新范围 | 不支持新增 C# 类型、C# Hotfix、原生插件更新，以及 Unity、Addressables、xLua 版本升级 |
| 首包 | 包含最小可启动资源、更新界面和兜底逻辑；业务资源远程下载 |
| 更新时机 | 进入游戏前检查；小更新静默下载，大更新提示用户，不兼容时强制升级 App |
| CDN | 本地使用 `http://localhost:8080`，Android 真机使用局域网 IP，正式环境使用 HTTPS CDN |
| 环境隔离 | `dev`、`staging`、`prod` 的 Manifest、Catalog、Bundle 和缓存命名空间必须隔离 |
| 版本规则 | `appVersion + minAppVersion + maxAppVersion + protocolVersion + resVersion + luaVersion` |
| 失败与回滚 | 非强更失败使用稳定缓存；强更失败阻止启动；通过 Manifest 指回旧 `resVersion` 回滚 |
| Lua 安全 | MVP 预留 Hash/Signature 字段；正式环境启用 Manifest 签名；Lua 加密可选 |
| Lua 加载 | MVP 启动时加载核心 Lua；第二阶段增加模块化异步加载 |
| IL2CPP | 持续维护 xLua 生成配置和 `link.xml`，Android/iOS 必须真机验证 |
| 程序集 | 第一阶段继续使用 `Assembly-CSharp`，第二阶段再进行 asmdef 隔离 |
| xLua 示例 | `Assets/XLua/Examples` 与 `Assets/XLua/Tutorial` 不进入正式编译和正式包 |

## 2. 总体架构

```text
HotUpdateLauncher
       │
       ├──────────────► EnvironmentService
       ├──────────────► VersionService
       │                       │
       ▼                       ▼
AddressablesService ──► CatalogUpdateService
       │                       │
       ▼                       ▼
AssetService ◄──────── ContentDownloadService
       │
       ▼
LuaPackageService ─────► LuaService / xLua
       │                        │
       ▼                        ▼
Lua 字节内存缓存            Main.lua → Lua 游戏逻辑
```

## 3. 模块划分

### 3.1 Bootstrap

- 读取运行模式与内置配置。
- 创建启动上下文并驱动状态机。
- 编排 Manifest、Catalog、下载、Lua 准备与启动。
- 向更新 UI 输出阶段、进度和错误。
- 管理重试、取消和最终失败状态。

推荐状态：

```text
Idle → Initialize → LoadBuiltinManifest → FetchRemoteManifest
→ CheckCompatibility → InitializeAddressables → CheckCatalog
→ UpdateCatalog → CalculateDownload → DownloadContent
→ PrepareLua → StartLua → Running / Failed
```

### 3.2 Environment

统一提供以下配置：运行模式、环境名、Manifest URL、Lua Label、Lua 入口、启动必需 Labels、大小更新阈值、网络超时、最大重试次数、离线策略和日志级别。

环境地址规则：

- `dev`：本地服务默认使用 `http://localhost:8080`。
- Android 真机联调：使用开发机局域网 IP，不能使用真机自身的 `localhost`。
- `staging`：使用独立测试 CDN 和独立版本空间。
- `prod`：只使用 HTTPS 正式 CDN。
- 各环境不得共用可写发布目录，缓存 Key 也应包含环境和平台。

平台密钥、CDN 凭据和私有 Token 不得进入运行时配置或仓库。

### 3.3 Version

- 加载内置和远端 Manifest。
- 比较客户端、内容、Lua 与协议版本。
- 判断强制升级、内容更新、离线启动或拒绝启动。
- 验证 Manifest 摘要或签名。
- 记录最近一次成功进入游戏的稳定版本。

### 3.4 Addressables

- `AddressablesService`：初始化及基础异步操作封装。
- `CatalogUpdateService`：检查和更新 Catalog。
- `ContentDownloadService`：计算大小、下载依赖、报告进度与重试。
- `AddressablesHandleTracker`：集中追踪和释放异步句柄。

### 3.5 Asset

- 加载普通资源、Prefab 和场景。
- 按 Address 或 Label 加载资源。
- 管理缓存、引用计数与句柄生命周期。
- 区分关键资源和非关键资源的失败策略。
- 向 Lua 暴露稳定且有限的资源接口。

### 3.6 Lua Package

- 按 Lua Label 异步加载脚本资源。
- 将 Address 规范化为 Lua 模块名。
- 检查重复模块、入口缺失及空内容。
- 建立 `模块名 → byte[]` 内存缓存。

### 3.7 Lua Runtime

- 创建并持有唯一 `LuaEnv`。
- 注册从内存缓存读取脚本的自定义 Loader。
- 执行 `Main.lua` 入口。
- 每帧调用 `LuaEnv.Tick()`。
- 提供明确的 C# 到 Lua 生命周期接口。
- 退出时先释放 Lua 引用和委托，再释放 `LuaEnv`。

### 3.8 Diagnostics

统一记录环境、版本、Catalog、下载进度、阶段耗时、错误码和 Lua 堆栈。日志必须包含失败阶段，便于区分网络、Addressables 和 Lua 问题。

### 3.9 Editor Tools

- 将 `.lua` 导入为可寻址的 `TextAsset`。
- 自动设置 Lua Address 和 Label。
- 执行 xLua 代码生成并校验 `link.xml`。
- 构建 Addressables Content。
- 生成 Manifest 和构建报告。
- 校验重复地址、缺失入口和错误远端路径。

## 4. 三种运行模式

| 模式 | Catalog/资源来源 | Lua 来源 | 用途 |
| --- | --- | --- | --- |
| Development | AssetDatabase 或开发资源 | 工程内 Lua | 快速开发与调试 |
| Local Simulation | 本地构建目录 | 本地 AssetBundle | 验证真实 Catalog 和 Bundle |
| Remote CDN | 远程 CDN | 远程 Lua Bundle | 测试服、正式服及真机更新 |

三种模式复用同一启动状态机和 Lua 入口，只替换内容提供方式，避免开发与线上形成两套逻辑。

## 5. 启动流程

```text
1. 加载首包内 Bootstrap 场景
2. 读取内置环境配置和 Manifest
3. 确定运行模式
4. Local Simulation/Remote CDN 模式读取对应环境 Manifest
5. 检查 App、内容和协议兼容性
6. 初始化 Addressables
7. 检查并更新 Catalog
8. 计算启动必需内容的下载大小
9. 按大小阈值决定静默下载或提示用户
10. 下载 Lua 与启动必需资源
11. 校验并预加载 Lua 到内存缓存
12. 创建 LuaEnv 并注册同步 Loader
13. 执行 require("Main") 和 Main.Start(context)
14. Lua 创建游戏首界面并接管业务逻辑
15. 将当前内容版本标记为稳定版本
```

Bootstrap 场景、更新界面、最小可启动资源和兜底逻辑必须位于首包；其余业务资源通过远程 Addressables 下载。

## 6. 资源更新流程

```text
读取并验证远端 Manifest
        ↓
检查 App 与内容兼容性
        ↓
Addressables.InitializeAsync
        ↓
CheckForCatalogUpdates
        ↓（存在更新）
UpdateCatalogs
        ↓
GetDownloadSizeAsync
        ├── 0 Byte → 准备 Lua
        ↓
大小策略判断与磁盘空间检查
        ↓
DownloadDependenciesAsync
        ├── 成功 → 校验关键内容 → 准备 Lua
        └── 失败 → 非强更使用稳定缓存 / 强更阻止启动
```

推荐 Label：

- `bootstrap`：首包或启动必需资源。
- `lua-core`：Lua 框架和入口。
- `game-core`：进入主界面前必需资源。
- `content-*`：进入游戏后按需下载。
- `optional-*`：活动或非必需资源。

运行时依赖 Address 或 Label，不依赖 Addressables Group 名称。

MVP 只在启动阶段下载并预加载 `lua-core`；第二阶段再引入模块化异步 Lua 包。普通业务资源仍可按 Label 按需下载。

## 7. Lua 脚本加载流程

xLua 自定义 Loader 是同步接口，而 Addressables 是异步接口。因此不能在 `require()` 内同步等待 Addressables 操作，必须先完成异步预加载：

```text
Addressables 下载 Lua Bundle
        ↓
按 lua-core Label 异步加载 TextAsset
        ↓
规范化模块名并检查冲突
        ↓
建立 Dictionary<string, byte[]> 缓存
        ↓
创建 LuaEnv
        ↓
注册 LuaEnv.AddLoader
        ↓
require("Main")
        ↓
Main.Start(context)
```

地址规范示例：

```text
Assets/Game/HotUpdate/Lua/Main.lua
→ lua/main
→ require("Main")

Assets/Game/HotUpdate/Lua/Framework/Event.lua
→ lua/framework/event
→ require("Framework.Event")
```

建议通过项目自己的 Editor `ScriptedImporter` 将 `.lua` 导入为 `TextAsset`，不需要第三方库，也不需要把源码改名为 `.lua.txt`。

## 8. 版本 Manifest 设计

Manifest 负责业务兼容性和发布决策；Addressables Catalog 继续负责 Bundle 位置、依赖和 Hash。

```json
{
  "schemaVersion": 1,
  "channel": "release",
  "platform": "Android",
  "appVersion": "1.0.0",
  "minAppVersion": "1.0.0",
  "maxAppVersion": "1.0.x",
  "protocolVersion": 1,
  "resVersion": "2026.07.03.1",
  "luaVersion": "1.0.3",
  "catalogUrl": "https://cdn.example.com/android/catalog.json",
  "mandatoryUpdate": false,
  "allowOffline": true,
  "entryModule": "Main",
  "requiredLabels": ["lua-core", "game-core"],
  "contentSize": 18350080,
  "timestampUtc": "2026-07-03T08:00:00Z",
  "hashAlgorithm": "SHA256",
  "signature": ""
}
```

版本判断：

- 客户端版本不在 `minAppVersion` 至 `maxAppVersion` 的兼容范围：强制升级 App。
- 协议版本不兼容：阻止进入游戏。
- `resVersion` 或 Catalog 变化：更新 Addressables 内容。
- `luaVersion` 变化：下载并加载新 Lua 内容。
- 非强制更新失败且 `allowOffline=true`：进入最近一次已验证的稳定缓存版本。
- 强制更新失败：阻止启动，不允许绕过版本兼容检查。
- 线上回滚：发布新的 Manifest，将 `resVersion` 和 Catalog 指回已验证的旧版本；不覆盖旧版本产物。

MVP 在结构中预留 `hashAlgorithm` 和 `signature`，并使用 Addressables Catalog Hash 做内容校验。正式环境必须增加 Manifest 非对称签名；私钥只保存在受控构建环境，客户端只包含公钥。Lua 内容加密属于可选增强，不能替代签名和完整性校验。

## 9. 异常处理策略

| 类型 | 示例 | 处理策略 |
| --- | --- | --- |
| 配置 | URL 缺失、模式非法 | 阻止启动并报告字段 |
| 网络 | 超时、断网、DNS 失败 | 有限次数指数退避重试 |
| Manifest | JSON 无效、签名失败 | 拒绝使用远端内容 |
| Catalog | 更新失败、不兼容 | 非强更尝试稳定缓存；强更终止 |
| 下载 | 空间不足、Bundle 损坏 | 分类提示，清理无效缓存后重试 |
| Lua 准备 | 模块冲突、入口缺失 | 不创建 LuaEnv，停留在更新界面 |
| Lua 运行 | 语法或运行时异常 | 记录 Lua 堆栈，回退或终止 |
| 非关键资源 | 可选内容缺失 | 使用占位内容并继续运行 |

只有关键资源校验通过且 `Main.Start` 成功后，才能把新版本标记为稳定版本；下载成功本身不代表版本可用。回滚通过发布 Manifest 指向旧 `resVersion` 完成，因此 CDN 必须保留可回滚版本的 Catalog 和 Bundle。

## 10. 编辑器打包流程

```text
1. 选择平台、渠道和环境
2. 校验 `dev/staging/prod` 环境隔离及远端路径
3. 导入 Lua，校验模块名、重复地址和入口
4. 执行 xLua Generate Code
5. 校验生成代码和 link.xml
6. 确认 xLua Examples/Tutorial 已从正式编译和打包范围排除
7. 收集 Lua 与资源到 Addressables Group/Label
8. 构建 Addressables Content
9. 收集 Catalog、Hash、Bundle 和内容大小
10. 生成版本 Manifest
11. 正式环境对 Manifest 签名
12. 输出按环境、平台和 resVersion 隔离的 CDN 发布目录
13. 生成构建报告
14. 由外部 CI/CD 上传产物
```

推荐 Group：

```text
HotUpdate-Bootstrap
HotUpdate-Lua-Core
HotUpdate-Game-Core
HotUpdate-Content
HotUpdate-Optional
```

CDN 上传凭据由 CI/CD 管理，编辑器工具和仓库均不保存密钥。

## 11. 推荐目录结构

```text
Assets/Game/HotUpdate/
├── Runtime/
│   ├── Bootstrap/
│   ├── Environment/
│   ├── Version/
│   ├── Addressables/
│   ├── Assets/
│   ├── Download/
│   ├── Lua/
│   ├── Diagnostics/
│   ├── UI/
│   └── Common/
├── Editor/
│   ├── Build/
│   ├── Addressables/
│   ├── Lua/
│   ├── XLua/
│   ├── Manifest/
│   └── Validation/
└── Lua/
    ├── Main.lua
    ├── Bootstrap/
    ├── Framework/
    │   ├── Event/
    │   ├── UI/
    │   ├── Network/
    │   └── Resource/
    ├── Game/
    └── Tests/
```

第一阶段明确继续使用 `Assembly-CSharp`，不新增 Runtime asmdef。第二阶段再为业务框架与 xLua 设计程序集边界，并处理独立程序集引用、生成代码和 Editor/Runtime 隔离。

## 12. MVP 与后续增强

### 12.1 MVP

1. 最小 Bootstrap 场景和启动状态机。
2. 三种运行模式与统一配置入口。
3. Addressables 初始化、Catalog 检查和更新。
4. 下载大小、进度、用户确认与有限重试。
5. 启动时下载并加载核心 `lua-core`，暂不支持异步 Lua 模块包。
6. Lua 异步预加载、内存缓存和同步 Loader。
7. `Main.lua` 启动入口。
8. 统一资源加载与释放服务。
9. 简化 Manifest 和兼容判断。
10. Windows Editor、Local Simulation 和 Remote CDN 完整闭环。
11. Android IL2CPP 真机验证，并持续维护 xLua 生成配置和 `link.xml`。
12. 正式构建排除 xLua Examples/Tutorial。

MVP 验收标准：

```text
修改 Main.lua
→ 构建 Addressables 内容
→ 发布到测试 CDN
→ 已安装客户端发现更新
→ 下载 Lua 远程资源
→ 无需重新安装客户端
→ 执行新 Lua 逻辑
```

### 12.2 后续增强

- iOS 支持及 iOS IL2CPP 真机验证。
- 正式环境 Manifest 非对称签名。
- 最近稳定版本与自动回滚。
- Lua 分包和按需模块加载。
- 后台预下载、下载并发和带宽控制。
- Wi-Fi/移动网络策略。
- 灰度、渠道和区域发布。
- 多 CDN 节点容灾。
- Addressables 句柄泄漏监控。
- Lua 错误上报、性能监控和沙箱。
- 自动化 CI/CD 与差异发布报告。
- DLC 或多 Catalog 内容。
- LuaEnv 安全重启。

C# Hotfix、新 C# 类型、原生插件热更新、WebGL，以及 Unity、Addressables、xLua 运行时版本升级均不在本框架支持范围内，不列入后续增强计划。

## 13. 已确认项与待配置参数

平台、热更新范围、首包、更新、CDN 环境、版本字段、失败回退、Lua 安全、Lua 加载阶段、IL2CPP、程序集和示例处理均已确认，见 1.1 节。

以下不再属于架构决策，进入实现前作为环境或产品参数配置：

- 小更新与大更新的字节阈值。
- Android 联调所用开发机局域网 IP。
- `staging` 与 `prod` 的实际 HTTPS CDN 域名。
- 网络超时、最大重试次数和重试间隔。
- 稳定缓存版本的保留数量及 CDN 旧版本保留周期。
- Manifest 签名算法、密钥轮换及公钥版本管理方案。
- `minAppVersion`/`maxAppVersion` 的版本区间比较规范。
