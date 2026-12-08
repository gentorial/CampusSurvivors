# 妮可幸存者（Campus Survivors）

基于 **Unity 6 (`6000.4.11f1`)** 开发的 2D 校园题材动作肉鸽幸存者游戏，支持桌面端、WebGL 与移动端横屏触控游玩。

- **在线试玩（WebGL）**：https://gentorial.github.io/CampusSurvivors/
- **数值百科 & 地图攻略站（Wiki）**：https://gentorial.github.io/CampusSurvivors/wiki/

> 武器、配件、元素核心、圣遗物、敌人、技能、伤害公式与交互地图等会频繁更新的游戏数据均由源码自动同步至 [Wiki](https://gentorial.github.io/CampusSurvivors/wiki/)，本 README 仅保留仓库级关键信息。

---

## 特性概览

- **互联校园地图**：多张通过传送门互联的校园地图，各自具备独立波次进度、场景机关（支持主动提前召唤 BOSS）与守护 BOSS，按难度层级逐级解锁推进。
- **肉鸽构筑与局内系统**：自动索敌武器、武器配件、元素核心与 BOSS 圣遗物自由搭配；内置局内背包、五分页图鉴与小地图导航。
- **无尽模式**：通关后可选择继续进入持续升压的无尽波次挑战。
- **Any% 速通榜**：通关结算页可自愿填写用户名上传用时（不点击不发起网络请求），主菜单左下角可查看前 50 名速通记录。
- **多端适配**：内置移动端虚拟摇杆、安全区适配与自定义 WebGL 模板（支持手机横屏引导与原生中文/虚拟键盘输入弹窗）。

---

## 操作说明

| 操作 | 桌面端按键 | 移动端 |
| --- | --- | --- |
| 移动（武器自动索敌） | `WASD` / 方向键 | 左侧虚拟摇杆 |
| 主菜单 / 升级与圣遗物选卡 | `1` `2` `3` `4` 或鼠标点击 | 点击屏幕 |
| 打开 / 关闭背包 | `Tab` / `B` / `I` | HUD 按钮 |
| 暂停 / 返回上一级 | `P` / `Esc` | HUD 按钮 / 返回键 |
| 死亡后重开 | `R` / 点击任意位置 | 点击任意位置 |
| 开发调试（仅 Editor / Development Build） | `F2` 开关训练场、`F1` 显示地图碰撞 | — |

---

## 快速开始

### 1. 运行游戏工程

1. 安装 **Unity 6 (`6000.4.11f1`)**（按需勾选 Windows / WebGL / Android Build Support）。
2. 在 Unity Hub 中打开本仓库根目录，待编译完成后打开 `Assets/Scenes/Main.unity` 直接按 **Play**。
3. 场景由 `GameBootstrap` 在运行时全自动装配，无需手动挂载 Prefab 或拖拽 Inspector 引用。

### 2. 本地预览 Wiki

需要 **Node.js 22+**：

```bash
cd wiki
npm ci
npm run dev
```

`dev` 与 `build` 会自动执行 `wiki/scripts/sync-data.mjs`，直接从 Unity 源码与地图 JSON 提取最新数值与必要贴图。

### 3. 速通榜后端（可选）

`worker/` 为基于 **Cloudflare Workers + D1（SQLite）** 的极简 Any% 排行榜服务，仅包含 `runs(id, name, ms)` 一张表与 `GET /runs`、`POST /runs` 两个接口（客户端默认地址定义在 `Assets/Scripts/Core/LeaderboardClient.cs`）：

```bash
cd worker
npx wrangler d1 execute campus-survivors-runs --remote --file=schema.sql
npx wrangler deploy
```

> 默认使用 `workers.dev` 域名，若需自建或迁移实例，修改 `worker/wrangler.jsonc` 中的 D1 绑定与 `LeaderboardClient.BaseUrl` 即可。

### 4. 本地打包与 CI 部署

- **编辑器菜单打包**：`Tools/Campus/打包 Windows 版`、`Tools/Campus/打包 WebGL 版`、`Tools/Campus/打包 Android APK`。
- **GitHub Actions**（`.github/workflows/build-and-deploy.yml`）：
  - 推送 `main` 时自动构建 Windows x64、macOS（`.app`）、Android（ARM64 APK）、WebGL 与 VitePress Wiki，并将 WebGL 部署到 GitHub Pages 根路径（`/`）、Wiki 部署到 `/wiki/`。
  - 推送 `v*` 标签（或手动 `workflow_dispatch` 指定 `release_tag`）时额外构建 iOS（Xcode 工程与未签名 IPA），并将各平台构建产物自动上传至对应的 GitHub Release。

---

## 仓库结构

```text
CampusSurvivors/
├─ Assets/
│  ├─ Scenes/Main.unity     # 主入口场景
│  ├─ Scripts/              # 运行时代码（Core / Data / Player / Enemy / Combat / Pickups / Spawning / World / UI）
│  ├─ Editor/               # 资产与场景工具、打包脚本、Probes 探针与 Tests 回归测试
│  ├─ Plugins/WebGL/        # WebGL 原生 JS 桥接（.jslib）
│  ├─ WebGLTemplates/       # 自定义移动端适配 WebGL 模板
│  ├─ Resources/            # 美术、音频、字体、地图配置（Maps/*.json）与 Shader
│  ├─ StreamingAssets/      # 菜单背景循环视频
│  └─ Data/                 # ScriptableObject 配置资产
├─ worker/                  # Cloudflare Workers + D1 Any% 速通榜后端
├─ wiki/                    # VitePress 数值百科、交互地图与构筑计算器
├─ Tools/                   # Python 美术与地图生成管线（ArtPipeline / MapPipeline）
├─ Docs/                    # 设计文档、UI 原型与预览图
└─ .github/workflows/       # 多平台构建、GitHub Pages 部署与 Release 发布
```

---

## 核心架构约定

修改代码时请保持以下不变量：

1. **零 Prefab / 零手动装配**：实体与 UI 由代码在运行时构建；`Assets/Scripts/Data/DefaultContent.cs` 与 `Assets/Resources/Maps/*.json` 为核心数值与地图配置的单一真相源。
2. **零 Unity 物理碰撞**：命中、接触与拾取全部采用距离与集合遍历，不依赖 Collider / Rigidbody。
3. **对象池与零 GC 热路径**：战斗实体统一经 `ObjectPoolManager` 回收复用，`DamageInfo` 为 `struct` 并按 `in` 传递。
4. **事件与暂停解耦**：逻辑层经 `GameEvents` 广播，UI 只订阅事件；多层弹窗统一通过 `GamePause`（引用计数）与 `UiModalStack` 管理。

---

## License

基于 [MIT License](LICENSE) 开源。
