# 校园幸存者（Campus Survivors）

基于 **Unity 6 (`6000.4.11f1`)** 开发的 2D 校园题材动作肉鸽幸存者游戏。

- **在线试玩（WebGL）**：https://gentorial.github.io/CampusSurvivors/
- **数值百科 & 地图攻略站（Wiki）**：https://gentorial.github.io/CampusSurvivors/wiki/

> 全量武器、配件、元素核心、圣遗物、敌人技能、伤害公式与交互地图均由源码自动同步至 Wiki，本 README 仅保留仓库级关键信息。

---

## 内容概览

- **5 张互联校园地图**：樱花大道、水上报告厅、郭沫若广场、食堂、操场，通过传送门自由穿梭，各自具备独立波次进度、场景机关与守护 BOSS。
- **构筑体系**：14 把自动索敌武器、23 件武器配件、4 大元素核心（网安·冰 / 化材·火 / 生命·毒 / 物理·雷，共 32 个节点）、9 件 BOSS 圣遗物。
- **敌人与局内系统**：30 种敌人、25 个技能，内置局内背包、五分页图鉴与小地图导航。

---

## 操作说明

| 操作 | 按键 |
| --- | --- |
| 移动 | `WASD` / 方向键（武器自动索敌） |
| 主菜单 / 升级与圣遗物三选一 | `1` `2` `3`（主菜单含 `4`）或鼠标点击 |
| 打开 / 关闭背包 | `Tab` / `B` / `I` |
| 暂停 / 返回上一级 | `P` / `Esc` |
| 死亡后重开 | `R` |
| 开发调试（仅 Editor / Development Build） | `F2` 开关训练场、`F1` 显示地图碰撞 |

---

## 快速开始

### 1. 运行游戏工程

1. 安装 **Unity 6 (`6000.4.11f1`)**（如需本地导出，同时勾选 Windows / WebGL Build Support）。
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

### 3. 本地打包与 CI 部署

- **编辑器菜单打包**：`Tools/Campus/打包 Windows 版`（输出至桌面 `CampusSurvivors/`）、`Tools/Campus/打包 WebGL 版`（输出至 `build/WebGL`）。
- **GitHub Actions**（`.github/workflows/build-and-deploy.yml`）：推送 `main` 时自动构建 Windows x64、WebGL 与 VitePress Wiki，并将 WebGL 部署到 GitHub Pages 根路径（`/`）、Wiki 部署到 `/wiki/`。

---

## 仓库结构

```text
CampusSurvivors/
├─ Assets/
│  ├─ Scenes/Main.unity     # 主入口场景
│  ├─ Scripts/              # 运行时代码（Core / Data / Player / Enemy / Combat / Pickups / Spawning / World / UI）
│  ├─ Editor/               # 资产与场景工具、打包脚本、Probes 探针与 Tests 回归测试
│  ├─ Resources/            # 美术、音频、字体、5 张地图配置（Maps/*.json）与 Shader
│  ├─ StreamingAssets/      # 菜单背景循环视频
│  └─ Data/                 # ScriptableObject 配置资产
├─ wiki/                    # VitePress 数值百科、交互地图与构筑计算器
├─ Tools/                   # Python 美术与地图生成管线（ArtPipeline / MapPipeline）
├─ Docs/                    # 设计文档、UI 原型与预览图
└─ .github/workflows/       # Win64 / WebGL / Wiki 自动构建与 Pages 发布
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
