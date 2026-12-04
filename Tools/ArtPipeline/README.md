# CampusSurvivors · AI 美术批量管线

> 给「中科大校园卡通风」吸血鬼幸存者游戏用的 ComfyUI 批量出图 + Unity 自动绑定工具链。

---

## 一、这套东西解决什么

手动点 ComfyUI 生成 139 张图，你会点到手指抽筋，而且风格必然不统一。

这里把流程拆成四步，每步都能单独重跑：

```
assets.csv  ──►  comfy_batch.py  ──►  out/*.png  ──►  postprocess.py  ──►  Assets/Art/Generated
   (表格)          (批量生成)          (白底原图)        (去背+裁切)           (Unity 直接用)
```

Unity 侧再跑一次菜单，139 个 `.asset` 的图标引用自动绑好。

---

## 二、三步跑通

### 1. 生成表格

```powershell
python build_manifest.py --force
```

扫描 `Assets/Data/**/*.asset`，把 5 武器 / 10 敌人 / 7 技能 / 23 配件 / 25 商店 / 4 核心 / 64 天赋节点全扫出来，生成 `assets.csv`。

### 2. 批量出图

```powershell
# 先试 3 张看风格
python comfy_batch.py --limit 3

# 满意了跑全量
python comfy_batch.py
```

### 3. 去背 + 绑定

```powershell
python postprocess.py --out ..\..\Assets\Art\Generated
```

然后 Unity 里点菜单 **Campus/美术/① 设置导入格式并绑定贴图**。

---

## 三、表格怎么填

`assets.csv` 每行一张图：

| 列 | 说明 |
|---|---|
| `category` | 类别，决定文件名前缀 + 风格模板 + 默认尺寸，**别乱改** |
| `asset_id` | 对应 `.asset` 里的 id，Unity 绑定靠它 |
| `display_name` | 中文名，只做参考 |
| `subject` | **英文画面描述**，这是你唯一需要认真填的列 |
| `style` | 额外风格词，会拼在风格模板后面 |
| `negative` | 额外负面词 |
| `size` | 生成尺寸，留空用类别默认 |
| `seed` | 固定种子，留空=随机（跑完会自动写回，方便复现） |
| `bg` | 预留，目前统一白底 |
| `status` | `pending` / `done` / `failed`，脚本只跑非 done 的 |
| `note` | 备注，别删（有类别信息） |

**改名字去哪改？** `name_en.py`，不是 CSV。因为 `build_manifest.py --force` 会重建 CSV，但不会覆盖 `name_en.py`。

---

## 四、模型选型（重要，别踩许可的雷）

你机器上原有 `obsessionIllustrious_vPredV20`（Illustrious 系），这次补了 `animagine-xl-4.0`。

| 模型 | 画质 | 商用许可 | 适合 |
|---|---|---|---|
| **Animagine XL 4.0** | 干净、开箱即用 | ✅ CreativeML Open RAIL++-M，可商用 | **本项目默认** |
| Illustrious 系 | 生态最大（LoRA 多） | ⚠️ 看具体文件 | 想加人物 LoRA 时 |
| NoobAI-XL | 社区最强、角色知识最深 | ❌ 禁止商用 | 别用于要发布的游戏 |
| Pony V6 | 风格库大 | ⚠️ 复杂 | 不推荐 |

**结论**：游戏素材是要发布/售卖的，NoobAI 直接排除。Animagine 是许可最干净、8GB 显存最舒服的选择。你平时跑二次元图也够用。

换模型只改 `art_bible.py` 里的 `CHECKPOINT`，或者临时 `--ckpt 文件名`。

---

## 五、二次元模型的两个坑（血泪）

### 坑 1：必须带质量标签

这类是 **booru tag 模型**，训练集里大部分是普通画作。不带 `masterpiece, best quality`，模型直接给你训练集最差的那 50%——表现为「糊」「色块」「变形」。

`art_bible.py` 里的 `QUALITY` 常量就是干这个的，**删了必崩**。

### 坑 2：画物品必须加 `no humans`

不加的话，模型会拼命往「书包」里塞个人。物品类模板里的 `no humans` 是 Danbooru 标签，专门干这个。

---

## 六、常见问题

**Q：出来全黑 / 纯剪影 / 抽象色块？**
A：99% 是 prompt 缺质量标签，或者写了 `silhouette` / `high contrast` 这类词。检查 `art_bible.py` 的 `QUALITY` 和 `NEGATIVE_BASE`。

**Q：出来一个品红色小菱形？**
A：那个 seed 下模型崩了。`--reseed` 重跑，或者换 seed。CSV 里的 `seed` 列删掉即可。

**Q：白粉笔画在白底上看不见？**
A：真实问题。描述里给粉笔加颜色（"colorful chalk"），别写 "white chalk"。

**Q：生成很慢？**
A：768×768 / 28 步在 RTX 5060 8G 上约 16-20 秒/张，139 张约 45 分钟。别开 preview。

**Q：中途断了？**
A：直接重跑同一条命令，已完成（status=done 且文件存在）的会自动跳过。

**Q：想重生成某几张？**
A：把那几行 `status` 改回 `pending`，或者 `--all --only A_01,B_01`。

---

## 七、调风格的正确方式

```powershell
# 只跑 1 张，改 subject 看效果，不碰 CSV
python comfy_batch.py --only A_01 --limit 1 --all --subject "your english prompt here" --out-name try01

# 换参数对比
python comfy_batch.py --only A_01 --limit 1 --all --cfg 6 --steps 30 --sampler dpmpp_2m --scheduler karras

# 忽略 CSV 里的旧 seed
python comfy_batch.py --only A_01 --limit 1 --all --reseed
```

参数优先级：命令行 > `art_bible.py`。

---

## 八、文件清单

| 文件 | 作用 | 你会改它吗 |
|---|---|---|
| `art_bible.py` | 模型、采样参数、风格模板、负面词 | **经常** |
| `name_en.py` | 中文名 → 英文画面描述 | **经常** |
| `assets.csv` | 批量表格 | 偶尔（seed/status） |
| `comfy_batch.py` | 批量生成 | 基本不动 |
| `postprocess.py` | 去背/裁切/描边 | 偶尔 |
| `build_manifest.py` | 扫 .asset 生成表格 | 加新资产时重跑 |

Unity 侧：`Assets/Editor/ArtAutoBinder.cs`

---

## 九、素材量参考

| 类别 | 数量 | 尺寸 | 用途 |
|---|---|---|---|
| weapon_icon | 5 | 768 | 商店/UI 图标 |
| enemy | 10 | 1024 | 战场立绘 |
| talent_core | 4 | 768 | 天赋树核心 |
| talent_node | 64 | 512 | 天赋节点（建议后期用「符号+底框」方案减少数量） |
| part | 23 | 512 | 配件图标 |
| skill_icon | 8 | 512 | 技能图标 |
| shop | 25 | 512 | 商店道具 |

合计 139 张，全量约 45-60 分钟。

---

## 十、下一步可以做的

1. **天赋图标合并**：64 个节点里很多概念重复，可以只生成 30 个符号，用「底框 + 染色」在 Unity 里合成。
2. **敌人调色变种**：精英怪用 Shader 换色，别重新生成。
3. **静帧动效**：呼吸缩放 / 上下浮动 / 挤压拉伸，用代码做，别做 AI 帧动画。
4. **训 LoRA**：攒够 30-50 张满意的图后，训一个「校园卡通风」LoRA，一致性会再上一个台阶。
