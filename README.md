# Smart Ranch Egg Control / 牧场精准控蛋套件

![Cover](preview.png)

> **Powered by AI / 由 AI 开发制作**  
> 本 Mod 的代码、配色方案、本地化与文档均由 AI 辅助设计与开发，源码完全开源。  
> Source / 源码仓库：[https://github.com/zheng-fc/ONI-SmartRanchEggControl](https://github.com/zheng-fc/ONI-SmartRanchEggControl)

为《缺氧》（*Oxygen Not Included*）打造的一套轻量级牧场控蛋自动化套件——提供**小动物传感器忽略在途物流**与全新独立建筑**精准拾蛋清扫器（牧场翠绿配色）**，**100% 不改动原版自动清扫器行为**，原生支持中文与英文双语本地化。

A lightweight ranch egg automation suite for *Oxygen Not Included* featuring an **Ignore In-Transit** Critter Sensor option and a standalone **Ranch Emerald Precision Egg Sweeper** building, leaving vanilla Auto-Sweepers 100% untouched with native EN/ZH localization.

---

## 核心功能（中文）

> **核心优势：不需要搭建复杂的自动化控制电路，一根线直连即精准控蛋！**  
> 告别缓冲门、过滤门、延时电路以及繁琐的隔墙外置运输装载器或多级轨道分流逻辑——只需要用一根自动化线简单直连 **「小动物传感器 + 精准拾蛋清扫器」**，即可直接实现牧场内小动物与蛋数量的精确控制与多余蛋自动运输（**零中途扔蛋、零批量多抓**）。

### 1. 小动物传感器「忽略处于运输状态」开关
- 选中任意小动物传感器（`LogicCritterCountSensor`）后，在原生侧边栏「计算小动物」「计算蛋」下方直接出现第 3 个独立勾选框：**「忽略处于运输状态」**（默认开启，可按单个传感器随时切换）。
- 开启后，房间计数自动排除已进入轨道物流的物体：
  1. **被运输装载器（`SolidConduitInbox`）存储中**
  2. **正在固体运输轨道（`SolidConduitFlow`）上运输中**
- **刻意保留自动清扫器抓取中（`SolidTransferArm`）的计数**：当玩家用小动物传感器直接控制清扫器电源时，保证清扫器将蛋顺利放入运输装载器后才切断绿信号，杜绝中途断电原地扔蛋造成的反复抓放死循环。
- 孵化器内的蛋、存储箱与地面上的小动物及蛋仍正常计入；完整支持存档序列化与原版 **「复制设置」** 工具。

### 2. 全新独立建筑：精准拾蛋清扫器（`PrecisionEggSweeper`）
- **建筑栏位置**：「运输」分类，紧跟原版「自动清扫器」之后；**科技解锁**：「固体运输（`SolidTransport`）」。
- **建筑规格与外观**：3×1、200 kg 精炼金属、120 W 耗电、9×9 抓取范围（半径 4 格）、360° 旋转、支持自动化信号输入；采用 **牧场翠绿（Ranch Emerald）** 永久逐符号 GPU 着色（翡翠绿清扫臂与吸管 + 浅青灰底座 + 暖金色软管与指示灯点缀），覆盖层切换永不掉色，建造预览、在建蓝图、建造栏与科技树图标全同步。
- **专属机制（原版自动清扫器 100% 不受影响）**：
  - **仅拾取小动物蛋**：自动忽略食物、矿石、煤炭等其他所有固体；
  - **严格单蛋抓取**：每次搬运任务按单枚蛋质量（`MassPerUnit`）精确预订并只抓取 **1 枚蛋**，不再一次性把整个牧场的蛋抓空；
  - **工作线程安全**：基于 `ConcurrentDictionary` 的无锁 O(1) 实例登记，兼容 `SolidTransferArm.AsyncUpdate` 多线程更新。

### 3. 零延迟重计 & Mod 兼容性
- **零延迟重新计数**：当蛋进入运输装载器或由精准拾蛋清扫器完成送达（含自动分配器、存储箱等目标）时，立刻刷新所有活跃传感器计数并更新自动化信号，无需等待 `Sim200ms` 轮询周期。
- **高兼容性**：精准拾蛋清扫器作为独立建筑（复用 `SolidTransferArm` 组件），与 **AdjustableSweeper**（可调范围清扫器）等增强型清扫器 Mod 良好兼容，且不修改原版自动清扫器的任何抓取逻辑；保持 `staticID: "SmartCritterSensor"` 与建筑 ID 不变，**100% 存档兼容**。

---

## Features (English)

> **Why This Mod: Zero Complex Automation Circuits Required!**  
> Say goodbye to buffer/filter gates, timer delays, and tricky cross-door conveyor loader layouts — simply connect a **Critter Sensor + Precision Egg Sweeper** with a single automation wire for exact room population control and automatic excess egg shipping (**no mid-carry drops, no over-fetching**).

### 1. Critter Sensor — "Ignore In-Transit" Toggle
- Adds a native 3rd checkbox (**Ignore In-Transit**, enabled by default per sensor) directly below *Count Critters* and *Count Eggs* in the Critter Sensor side screen.
- Excludes critters and eggs that are already in conveyor logistics:
  1. **Stored inside a Conveyor Loader (`SolidConduitInbox`)**
  2. **Moving along Conveyor Rails (`SolidConduitFlow`)**
- **Intentionally keeps Auto-Sweeper-held items counted**: prevents sensor-controlled sweepers from losing power mid-carry and dropping eggs on the floor in an endless loop.
- Supports save serialization and the vanilla **Copy Settings** tool.

### 2. New Standalone Building — Precision Egg Sweeper (`PrecisionEggSweeper`)
- **Build Menu**: *Shipping* (Conveyance) tab right after the vanilla Auto-Sweeper; unlocked with **Solid Transport**.
- **Specs & Visuals**: 3×1, 200 kg Refined Metal, 120 W, 9×9 reach (range 4), 360° rotation, automation input port; styled in **Ranch Emerald** via overlay-immune per-symbol GPU tinting (`SetSymbolTint`: emerald arm & tube, clean light mint-cyan housing, warm gold wire & light accents) across completed buildings, placement previews, under-construction blueprints, build menu, tech tree, and Codex icons.
- **Behavior (Vanilla Auto-Sweepers 100% Untouched)**:
  - **Eggs Only**: ignores food, ore, coal, and all other solids.
  - **Strictly 1 Egg Per Trip**: reserves and fetches exactly 1 egg (`MassPerUnit`) per chore regardless of room layout.
  - **Thread-Safe Filtering**: O(1) `ConcurrentDictionary` registry safe for worker-thread `SolidTransferArm.AsyncUpdate`.

### 3. Zero-Delay Recount & Mod Compatibility
- Immediately refreshes active egg-counting sensors when an egg enters a Conveyor Loader or is delivered by a Precision Egg Sweeper, eliminating `Sim200ms` polling lag.
- Compatible with **AdjustableSweeper** and other Auto-Sweeper mods since `PrecisionEggSweeper` is an independent building and vanilla `SolidTransferArm` behavior is untouched. Fully save-compatible (`staticID: "SmartCritterSensor"` unchanged).

---

## 编译与安装 / Build & Install

```powershell
dotnet build SmartCritterSensor.csproj -c Release
```

如游戏安装路径与默认路径不同，可通过参数指定 `Managed` 目录：
```powershell
dotnet build SmartCritterSensor.csproj -c Release /p:GameManagedDir="YOUR_ONI_PATH\OxygenNotIncluded_Data\Managed"
```

编译完成后将自动部署至 / Automatically deploys to：
`%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\dev\SmartCritterSensor\`

## License

MIT License — see [LICENSE](LICENSE).
