# WinGlass v2.0.22 — 模糊开关与百分比强度滑块 / Blur toggle & percentage slider

- Windows 11 x64（Intel / AMD 64 位）：[下载 / Download WinGlass-v2.0.22-x64.exe](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.22/WinGlass-v2.0.22-x64.exe) · [SHA-256](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.22/WinGlass-v2.0.22-x64.exe.sha256)
- Windows 11 ARM64（Snapdragon X / Surface ARM / ARM 虚拟机）：[下载 / Download WinGlass-v2.0.22-arm64.exe](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.22/WinGlass-v2.0.22-arm64.exe) · [SHA-256](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.22/WinGlass-v2.0.22-arm64.exe.sha256)

- **全新模糊控制逻辑**：改为 **「启用背景模糊」开关 + 「模糊强度」百分比滑块（30%–100%）**，不再使用容易让人误解的 `px` 单位：
  - 关闭开关：完全不模糊，滑块自动禁用；
  - **30%（系统默认）**：直接使用 Windows 11 DWM 原生 `HostBackdropBrush` 自带模糊，不叠加任何额外高斯模糊；
  - **31%–100%**：平滑叠加额外高斯模糊至系统允许上限 `250.0f`；
  - 调整立即生效，从 `100%` 拖回 `30%` 也会实时恢复，不冻结背景。
- **自动迁移旧配置**：设置升级为 `AppearanceV2`（`HKCU\Software\WinGlass\Auto`），自动读取并迁移旧版 `AppearanceV1`。
- **验证结果**：x64 专项测试全部通过（`--pure` 39/39、`--panel` 33/33、`--stack-flicker` 12/12、`--flicker` 8/8）；实测黑白边界亮度 `off=11`、`30%=32`、`100%=105`、回切 `30%=32`。ARM64 版已交叉编译并通过 PE 头校验（`Machine=0xAA64`、`Magic=0x020B`），尚未在实体 ARM64 设备上实测。

- Replaced the pixel radius slider with an **Enable background blur** toggle and a **30%–100%** strength slider (`30%` = pure Windows 11 DWM `HostBackdropBrush`, `31%–100%` = extra Gaussian blur up to `250.0f`). Settings migrate automatically from `AppearanceV1` to `AppearanceV2`.
- Focused x64 tests passed (`--pure` 39/39, `--panel` 33/33, `--stack-flicker` 12/12, `--flicker` 8/8). ARM64 build cross-compiled and PE-verified on x64 hardware; physical ARM64 testing remains pending.

升级前请从托盘完全退出旧版，再运行新版。原有外观设置会自动迁移保留。

Exit the previous version from the tray before launching the new executable. Existing appearance settings migrate automatically.

---

# WinGlass v2.0.21 — Windows 11 全架构适配（x64 + ARM64） / Windows 11 x64 & ARM64 support

- Windows 11 x64（Intel / AMD 64 位）：[下载 / Download WinGlass-v2.0.21-x64.exe](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.21/WinGlass-v2.0.21-x64.exe) · [SHA-256](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.21/WinGlass-v2.0.21-x64.exe.sha256)
- Windows 11 ARM64（Snapdragon X / Surface ARM / ARM 虚拟机）：[下载 / Download WinGlass-v2.0.21-arm64.exe](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.21/WinGlass-v2.0.21-arm64.exe) · [SHA-256](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.21/WinGlass-v2.0.21-arm64.exe.sha256)

Windows 11 官方仅支持 **x64** 和 **ARM64** 两种架构（已不再支持 32 位 x86），本次同步提供两个原生便携版。

- **ARM64 原生适配**：使用 Roslyn `csc.exe` 交叉编译生成原生 PE32+ ARM64 程序（`Machine=0xAA64`、`ILONLY`），直接运行于 Windows 11 22H2+ 内置的 `.NET Framework 4.8.1` ARM64 CLR。
- **跨架构 ABI 加固**：`HostBackdrop` 涉及 `Vec2` 参数的接口改用 `[ComImport]`（`IVisualCom` / `IRoundedRectCom`），确保 ARM64 AAPCS64 HFA 浮点寄存器调用正确；`DWM_THUMBNAIL_PROPERTIES` 修正为 `Pack=1`（精确 45 字节，匹配 Windows SDK `dwmapi.h`）；所有原始 COM/Win32 委托显式标注 `StdCall`；`WParam` 转换改为 `unchecked((int)m.WParam.ToInt64())`。
- **清单与构建脚本**：新增 `v2/WinGlass.manifest`（Windows 10/11 兼容、`asInvoker`、`PerMonitorV2`、`<supportedArchitectures>amd64 arm64</supportedArchitectures>`）；升级 `v2/build.ps1` 支持 `-Architecture all|x64|arm64` 并自动校验 PE 头。
- **验证说明**：x64 专项测试全部通过（`--pure` 35/35、`--stack-flicker` 9/9、`--flicker` 8/8，144/144 无异常）。ARM64 版本已在本机 x64 环境交叉编译并通过 PE / CLR 头校验，尚未在实体 ARM64 设备上运行测试。

- Native portable builds for both architectures officially supported by Windows 11: **x64** (`.NET Framework 4.8`) and **ARM64** (`.NET Framework 4.8.1`, built into Windows 11 22H2+). Microsoft dropped 32-bit x86 starting with Windows 11.
- Cross-arch ABI hardening: `[ComImport]` `IVisualCom`/`IRoundedRectCom` for ARM64 AAPCS64 HFA `Vec2` marshaling, `Pack=1` 45-byte `DWM_THUMBNAIL_PROPERTIES`, explicit `StdCall` delegate attributes, 64-bit-safe `WParam` casts, embedded `v2/WinGlass.manifest`, and upgraded `v2/build.ps1` with PE header verification.
- Focused x64 tests passed (`--pure` 35/35, `--stack-flicker` 9/9, `--flicker` 8/8). The ARM64 build was cross-compiled and PE/CLR-header verified on x64 hardware and has not yet been executed on a physical ARM64 device.

升级前请从托盘完全退出旧版，再运行新版。原有外观设置会保留。

Exit the previous version from the tray before launching the new executable. Existing appearance settings are preserved.

---

# WinGlass v2.0.20 — 原生 HostBackdrop 背景模糊 / Native HostBackdrop blur

Windows 11 x64 · [下载 / Download WinGlass v2.0.20](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.20/WinGlass-v2.0.20-x64.exe) · [SHA-256](https://github.com/Naiqey-Star/win-glass/releases/download/v2.0.20/WinGlass-v2.0.20-x64.exe.sha256)

- 普通模式改用 Windows 11 原生 `Windows.UI.Composition` `HostBackdropBrush` 与 `GaussianBlurEffect`（配合 `DWMWA_USE_HOSTBACKDROPBRUSH` 与原生圆角几何裁切），不再通过未公开 `#147` 共享缩略图接口手动克隆下层窗口，保留多层真实透视与 Wallpaper Engine 动态壁纸支持；若系统关闭透明效果或初始化失败则自动回退到原有 DComp 路径，实验性前景保护仍可在同一窗口上双向切换。
- 修复多层叠加下将模糊半径切到 0 再恢复时复用旧 `HostBackdropBrush` 导致的背景冻结问题：隐藏时仅关闭视觉可见性，切换非零半径时直接原子替换为新的背景画刷对。
- 专项测试全部通过：`--pure` 33/33、`--stack-flicker` 9/9（双层/三层透色、底层实时更新、0/5 px 模糊、圆角裁切、保护模式切换及 `ULW_ALPHA` 72/72 无异常，最长 tick 1 ms）、`--flicker` 8/8（144/144 无异常）。未修改 CatCursor 或 MPO。实际显示器的视觉表现仍需肉眼确认。
- Normal mode now renders live blur via Windows 11's native `Windows.UI.Composition` `HostBackdropBrush` and `GaussianBlurEffect` with rounded-rectangle geometry clipping instead of cloning lower windows with undocumented `#147` thumbnails, while preserving multi-layer transparency, Wallpaper Engine, and automatic DComp fallback. Focused tests passed (`--pure` 33/33, `--stack-flicker` 9/9, `--flicker` 8/8); no CatCursor or MPO changes. Physical display behavior remains to be confirmed visually.

已知限制：应用内部自行绘制的元素无法单独过滤。开启实验性前景保护后，两层窗口叠放时，已消失的图形仍可能短暂留下偏暗区域。此现象在 v2.0.9 和 v2.0.10 的 4 px、69% 透出测试中均有出现。

The filter covers separate windows only. With experimental protection enabled, an erased shape may briefly leave a dark patch in stacked windows. Reproduced in both v2.0.9 and v2.0.10.

---

# WinGlass v2.0.9

Windows 11 x64 · [下载 / Download WinGlass v2.0.9](https://github.com/Naiqey-Star/win-glass/raw/v2.0.9/v2/releases/WinGlass-v2.0.9-x64.exe) · [SHA-256](https://github.com/Naiqey-Star/win-glass/blob/v2.0.9/v2/releases/WinGlass-v2.0.9-x64.exe.sha256)

精简首页，重绘开关效果对比图。程序功能不变，已有用户无需升级。

A shorter README and a new before-and-after illustration. No functional changes. Existing users can skip this update.

---

# WinGlass v2.0.8 — 自适应背景跟随 / Adaptive backdrop tracking

Windows 11 x64 · .NET Framework 4.8

[下载便携版 / Download](v2/releases/WinGlass-v2.0.8-x64.exe) · [SHA-256](v2/releases/WinGlass-v2.0.8-x64.exe.sha256) · [完整更新日志 / Changelog](CHANGELOG.md)

- 拖动、缩放或用键盘移动窗口时，按当前窗口和下层窗口的最新位置对齐背景。连续变化合并处理，减少画面错位。
- 平移时复用已有图层。移动期间提高检查频率，停稳后自动恢复常规频率，无需额外设置。
- WinGlass tracks changes to the foreground and underlying windows, reuses existing layers during moves and returns to its normal polling interval after motion stops.

升级前请从托盘完全退出旧版，再运行新版。原有外观设置会保留。

Exit the previous version from the tray before launching the new executable. Existing appearance settings are preserved.

---

# WinGlass v2.0.7 — 自定义全局快捷键 / Custom global shortcut

Windows 11 x64 · .NET Framework 4.8

[下载便携版 / Download](v2/releases/WinGlass-v2.0.7-x64.exe) · [SHA-256](v2/releases/WinGlass-v2.0.7-x64.exe.sha256) · [完整更新日志 / Changelog](CHANGELOG.md)

- 在主面板点击“更改快捷键”，可以直接录制，或选择一个主键搭配 Ctrl、Alt、Shift、Win。保存后立即生效，下次启动自动恢复。
- 可清除绑定或恢复默认 F1。新组合被占用或由系统保留时，原绑定继续生效。单独绑定字母或数字可能影响输入。
- Record a shortcut or choose a key and optional modifiers. Save to apply immediately and persist across restarts. Clear it for tray-only control or restore F1. Conflicting changes leave the previous binding intact.

升级前请从托盘完全退出旧版，再运行新版。原有外观设置会保留。

Exit the previous version from the tray before launching the new executable. Existing appearance settings are preserved.

---

# WinGlass v2.0.6 — 动画背景与窗口层叠 / Animated backdrops and window stacking

Windows 11 x64 · .NET Framework 4.8

[下载便携版 / Download](v2/releases/WinGlass-v2.0.6-x64.exe) · [SHA-256](v2/releases/WinGlass-v2.0.6-x64.exe.sha256) · [完整更新日志 / Changelog](CHANGELOG.md)

## 本次更新 / What's new

- **动画与随机色块**：移除所有剩余图片、封面保护相关分支，清除旧取色入口、网易云专用判断及区域扩张填充。鼠标静止时也会刷新真实模糊画面，调整多层柔影合成，降低动画和窗口叠放时的异常色块。
- **真实下层透视**：上层玻璃保留下层窗口实际透明度和玻璃场景，设置面板在下层时可正常透出。调整窗口前后顺序会重算依赖，避免循环捕获；排除导致左上白块的后台辅助窗口。
- **窗口边角及输入**：按圆角偏好、窗口实际形状、DPI 和最大化状态裁切模糊边界。快速指针移动时刷新完整背景，并排除输入法候选框、拖动浮窗等临时窗口。
- **设置**：默认自动判断、5 px 高斯模糊、25% 背景透出。文字和图标保护标为实验性，默认关闭，展开后可调节容差、羽化和柔影。所有参数按当前 Windows 用户自动保存。

- **Animated backdrops:** Remove the remaining artwork-related processing, including an unused sampling entry point, app-specific player logic and region expansion. Refresh blur even when the pointer is stationary; separate layered shadow processing to reduce rendering artifacts.
- **Live stacked transparency:** Composite the current transparency and glass scene of lower windows, including the settings panel when visible behind the target. Recalculate dependency order as windows are restacked and avoid feedback loops; exclude the background helper window responsible for a ghost patch.
- **Borders and temporary input windows:** Match the actual corner preference, shape, DPI, and maximized state. Refresh during fast pointer movement and exclude transient IME/candidate and drag windows.
- **Settings:** Auto background mode, 5 px blur and 25% transmission by default. Text and icon protection is experimental and off by default; its extra controls appear only when enabled. Save appearance parameters per Windows user.

This release includes the accumulated local changes from v2.0.3–v2.0.5; those intermediate versions were not separately published. / 本次汇总 v2.0.3–v2.0.5 本地测试版的全部改动。

## 验证 / Verification

- 自动取色和已知底色两轮综合回归各 **105/105** 通过，包含多窗口透出、圆角像素、前景保护、临时窗口排除、窗口还原及动画刷新。四个动画元素同时变化时，连续 64 帧空白区域未检测到新增色块。
- Both automatic and known-background synthetic WinForms regression runs passed **105/105** checks. The animation fixture exercised four moving elements and checked blank areas over 64 frames without detecting an added color patch.
- 实际应用中的偶发问题仍需观察，不能保证任意 GPU 自绘程序、图片或半透明 UI 的像素级保护；定期刷新可能增加 GPU 开销。 / Intermittent behavior in real applications may differ. Pixel-perfect foreground segmentation is not guaranteed, and periodic refresh can increase GPU usage.

升级前从托盘完全退出旧版，再运行下载的便携程序。运行后沿用当前用户开机启动行为，保存的设置会继续使用。 / Exit the previous version from the tray before launching the portable executable. Saved settings are retained and the current-user startup entry follows the executable path.

---

# WinGlass v2.0.2 — 前景清晰度修复 / Foreground clarity

[下载 / Download](v2/releases/WinGlass-v2.0.2-x64.exe) · [SHA-256](v2/releases/WinGlass-v2.0.2-x64.exe.sha256)

窗口应用玻璃效果时，背景透出比例在 300 毫秒内从 0% 平滑过渡到设定值，手动调节即时生效。玻璃层与设置面板从 Alt+Tab 和任务栏隐藏。通过托盘菜单打开设置，关闭面板后继续在后台运行。纯色背景下，高对比度笔画与羽化、柔影分开合成，减少调整模糊和背景透出比例时文字与图标变淡的问题。 纹理模式沿用原有处理。图片和封面识别保持移除。升级时先从托盘退出旧版。

Background transmission eases from 0% to the selected value over 300 ms on attachment. Moving the slider takes effect immediately. Glass overlays and settings use tool windows to stay out of Alt+Tab and the taskbar. Reopen settings from the tray. On solid backgrounds, high-contrast strokes now render separately from feathering and shadows to keep text and icons clear when blur or transparency changes. Textured backgrounds retain the existing processing. Automatic artwork detection remains removed. Exit the old version from the tray before upgrading.

## Verification / 测试

- Windows 11 x64 · 基础测试 13/13，窗口发现 15/15，自动取色与已知底色的视觉及恢复测试各 62/62（含窗口样式检查）。
- Synthetic WinForms fixture, 8 samples per setting. The black stroke stayed #000000 at 14 px blur with 100% and 45% transmission, after toggling protection, and at 10 px / 35% in auto mode. Actual apps may differ.

---

# WinGlass v2.0.1 — 简化前景保护 / Simplified foreground protection

Windows 11 x64 · .NET Framework 4.8

[下载便携版 / Download](v2/releases/WinGlass-v2.0.1-x64.exe) · [SHA-256](v2/releases/WinGlass-v2.0.1-x64.exe.sha256)

- 移除“自动识别图片和封面”、图片控件扫描、播放器封面检测及独立图片合成层。文字和图标保护继续可用。图片里接近底色的部分可能透出背景。
- Removed the automatic image and album cover option, UI Automation image scanning, player artwork detection and separate image overlays. Text and icon protection remains available. Parts of images close to the background color may become transparent.
- 升级前请从托盘完全退出旧版，再运行新版。运行后会更新当前用户的登录启动项。
- Exit the previous version from the tray before launching. Launching updates the current user's startup entry.

## Verification / 验证

Pure checks 9/9, window discovery 15/15, visual and restoration checks 37/39. Live backdrop changes, Gaussian blur, resize and restoration passed. Two checks also reported in v2.0.0 still fail. The foreground test mark can fade with blur enabled or at 45% background transmission.

基础测试 9/9，窗口发现 15/15，视觉与还原测试 37/39。实时背景、模糊、缩放与还原通过。仍有两项旧版已有的前景测试失败，在开启模糊或背景透出 45% 时，前景标记可能变淡。

---

# WinGlass v2.0.0 — live glass engine / 实时玻璃引擎

**Windows 11 x64 · .NET Framework 4.8**

Portable build: `WinGlass-v2.0.0-x64.exe` (standalone). The exact build is available in [the v2 artifact directory](v2/releases/) and is also intended as a release asset.

SHA-256: `963b3250de281e0aa9c0cc67c99418b827088f54e3fa1b57214e28334c6bfa1f`

## 新版内容 / What's new

- A separate DirectComposition engine constructs a live view of the windows below the selected target and applies Gaussian blur to that lower scene. Gaussian radius and background transmission are independent.
- Ordinary windows are detected automatically, with event notifications, a bounded readiness retry, and a fallback discovery interval of at most 100 ms. The first content frame must exist before safe sampling and attachment; an instantaneous effect before that frame is not guaranteed.
- Faster background calibration uses bulk pixel sampling and a confident coarse flat-color path, with detailed fallback for uncertain or textured scenes.
- Foreground matte and recognized image regions attempt to retain readable content and artwork. Image clipping, feathering and soft-shadow controls remain configurable.
- F1 / tray pause restores the original native layered-window state; restoration failures remain pending rather than reviving the overlay. Fullscreen windows are excluded.
- The original Python implementation remains intact and can be used as a fallback. v2 does not yet recreate all v1.x focus/hover/cascade rules, customizable shortcuts, or languages.

## 实测 / Verification

Tests used disposable, synthetic WinForms fixtures on a visible Windows 11 desktop. The normal production tray utility was not launched by the test harness.

| Check | Observed result |
| --- | --- |
| Event discovery / readiness tests | 15 passed, 0 failed |
| Median show-to-attach, simulated 350 ms polling | 422 ms (465 / 391 / 422) |
| Median show-to-attach, event-driven | 107 ms (102 / 107 / 109), ~75% lower |
| Calibration / DComp scene | 45–58 ms / 10–13 ms in the recorded trials |
| Visual/restoration assertions | 35 passed, 2 inherited foreground-color assertions failed |
| Live lower-scene pixel proof | Green (27,205,42) changed to red (225,27,37) while blue (27,57,225) stayed unchanged |
| Maximum nearby edge difference, radius 0 → 14 | 339 → 13 |
| 45% background transmission and original native restoration | Passed |

The two strict foreground-color failures also existed in Auto 07 and Auto 10. The background is demonstrably live and Gaussian blur acts on the lower scene; pixel-perfect foreground color recovery across all apps remains unverified. No user screenshots, session logs, or private data are included.

## Migration and limits / 迁移与限制

Windows 11 x64 only for this build. The engine depends on an undocumented DWM shared-thumbnail entry point and may be affected by Windows updates. Protected/inaccessible windows and special overlays may be skipped. F1 is the current v2 global shortcut when available, and the tray provides an alternative. Prior v1.x installations and old Auto instances must be exited before starting v2; do not run two opacity managers at once. Force-killing or an OS crash may leave affected windows altered, whereas normal pause/exit attempts verified restoration.

新版并非 v1.x 全功能平替：焦点/悬停/层叠透明度规则、可自定义热键及多语言界面仍由旧 Python 引擎提供。Windows 11 版本变化、受保护窗口或应用自绘前景可能导致不兼容。先完全退出旧版，再试用新版本；优先使用 F1 或托盘菜单正常退出，不要强制结束进程。

See the [v2 guide](docs/win-glass-v2.md) for controls, migration, and build instructions. The existing all-rights-reserved license policy is unchanged.

---

# Historical v1.x release notes / 历史版本发行说明

# v1.7.0 — 托盘菜单：右键绑全局快捷键 / 13 种界面语言 / Win11 圆角

> **一句话**：右键托盘菜单里任意一项就能**录一个全局快捷键**（按下即绑、自动保存）；
> 菜单底部多了「语言」子菜单，内置 13 种语言随时切换；菜单边框自动适配 Windows 11 圆角。

让当前正在用的窗口保持清晰、其余窗口自动变半透明的小工具。常驻系统托盘，退出时全部还原。

---

## 📦 下载

| 文件 | 大小 | 说明 |
| --- | --- | --- |
| `win_glass_setup_v1.7.0.exe` | 29.9 MB | **安装包**（双击即装，**不需要管理员权限**，不弹 UAC） |
| `win_glass_setup_v1.7.0.exe.sha256` | 94 B | 上述文件的 SHA256 校验值 |

包内已含运行时，**目标机器不需要安装 Python**。

```
282d9ebcfd300418907ca651e5fab629f7bd861dfcf9eae6e01db9bb62c9c2bd  win_glass_setup_v1.7.0.exe
```

### 校验下载文件

```bash
# Linux / macOS
sha256sum -c win_glass_setup_v1.7.0.exe.sha256
```
```powershell
# Windows PowerShell
(Get-FileHash .\win_glass_setup_v1.7.0.exe -Algorithm SHA256).Hash.ToLower()
```

---

## 🚀 安装与使用

1. 双击 `win_glass_setup_v1.7.0.exe`
   > 安装包本身是命令行程序，会有一个黑窗口显示安装进度，属正常现象。
   > 从旧版本升级安装**直接覆盖即可**，配置文件里已有的取值会保留。
2. 开始菜单搜索 **win_glass** 打开 → **不会再有任何命令行窗口**
3. 右下角托盘出现图标即已在工作

| 托盘操作 | 效果 |
| --- | --- |
| 左键单击 | 暂停 / 继续（暂停时所有窗口立刻恢复 100%） |
| 右键 | 暂停、立即恢复、悬停开关、全屏开关、**层叠衰减开关**、**四个滑块**、**渐隐时间**、打开日志、退出 |

### 右键菜单长这样

```
┌──────────────────────────────────┐
│ 暂停（所有窗口恢复 100%）            │
│ 立即把所有窗口恢复 100%              │
│ 悬停半透明（未聚焦窗口 → 88%）        │
│ 全屏窗口固定 100%                   │
│ 层叠衰减（第 1~4 层 40/28/20/14%）   │  ← 本版新增：点一下整体开/关
├──────────────────────────────────┤
│ 非聚焦最低透明度           40%   │
│ ●━━━━━━━━━━━━━━━○──────────── │  ← 细轨道 + 圆形手柄，悬停变大
│ 聚焦最高透明度            100%   │
│ ●━━━━━━━━━━━━━━━━━━━━━━━━━━○ │
│ 悬停插值系数               0.8   │
│ ●━━━━━━━━━━━━━━━━━━━━━○───── │
│ 层衰减系数                 0.7   │  ← 本版新增：0.1 ~ 1.0，步进 0.1
│ ●━━━━━━━━━━━━━○────────────── │
├──────────────────────────────────┤
│ 渐隐时间…                 500 ms │
├──────────────────────────────────┤
│ 打开日志                          │
│ 退出（还原全部窗口）                │
└──────────────────────────────────┘
```

### 「层叠衰减」怎么用

**解决的问题**：桌面上开着 5 个窗口，其中 4 个未聚焦。以前这 4 个全是同一个透明度（比如 40%），
彼此**没有任何层次** —— 看不出谁压在谁上面，视觉上会糊成一片。

**做法**：把所有**普通未聚焦窗口**按 Windows 的 **Z 序**（最顶 → 最底）依次编号，
第 1 层用「非聚焦最低透明度」，之后每一层乘一次「层衰减系数」：

```
输入
  base   = 非聚焦最低透明度（滑块，默认 40%）
  ratio  = 层衰减系数（滑块，默认 0.70）
  floor  = 下限 5%（写入代码的常量）
  层级号 = 该窗口在所有「普通未聚焦窗口」里排第几（1 起）

输出（不透明度，整数百分比）
  第 1 层 = base
  第 n 层 = 四舍五入( 第 n−1 层已经显示出来的整数 × ratio )，但不低于 floor
```

以默认值 `base = 40%`、`ratio = 0.70` 为例：

| 层级 | 计算 | 结果 |
| --- | --- | --- |
| 第 1 层 | 起点 | **40%** |
| 第 2 层 | 40 × 0.7 = 28 | **28%** |
| 第 3 层 | 28 × 0.7 = 19.6 → 20 | **20%** |
| 第 4 层 | 20 × 0.7 = 14 | **14%** |
| 第 5 层 | 14 × 0.7 = 9.8 → 10 | **10%** |
| 第 6 层 | 10 × 0.7 = 7 | **7%** |
| 第 7 层及以下 | 7 × 0.7 = 4.9 → 但下限 5 | **5%** |

把「非聚焦最低透明度」滑块拖到 **50%**（「聚焦最高透明度」拖到 90%），
那么四个窗口就是：**聚焦 90% / 第 1 层 50% / 第 2 层 35% / 第 3 层 25%**。

拖动「层衰减系数」，菜单上面那行「**层叠衰减（第 1~4 层 xx/xx/xx/xx%）**」会
**实时跟着变**，所见即所得。

> 点一下菜单里那一项就能**整体开关**层叠衰减；关掉后所有未聚焦窗口统一用最低值
> （即 v1.5.0 及以前的行为）。命令行对应 `--no-layer-decay` / `--layer-decay-ratio`。
> 改完自动写进 `%LOCALAPPDATA%\win_glass\config.json`（键名 `layer_decay` / `layer_decay_ratio`）。

### 三层递推，为什么这么算

1. **四舍五入就是四舍五入**，不是编程语言默认的"银行家舍入"。
   Python 内建 `round(24.5)` 会给 `24`，而这里必须是 `25`，所以自己实现了 `round_half_up()`。
2. **乘的是"上一层已经取整显示的值"**，而不是 `base × ratio^(n−1)`。
   好处是你**在屏幕上看到 28% 就能心算出下一层是 19.6 → 20%**，每一层都能肉眼验证。
   代价是舍入误差顺层累积 —— 这是**有意**的取舍：链内自洽、肉眼可验，
   比"绝对精确但与屏幕对不上"更符合这个工具的定位。
3. **只有"普通未聚焦窗口"参与编号。**
   全屏 / 聚焦 / 最大化 / 置顶**都不占层级号**、也不参与递减（它们走各自更高的优先级）。
   尤其是**置顶窗口**：它物理上位置很靠上，若让它占号，它下面所有窗口会被整体推低一层，
   而它自己又不参与递减 —— 层级就完全无法解释了。一句话：
   **"视同聚焦"的窗口既不被层叠压暗，也不影响别人的层号。**

### 层级一变，结果怎么更新

引擎每轮重算（默认 **0.15 秒**一次）都完整走三趟：

```
第 1 趟  逐个窗口判定状态（全屏 / 聚焦 / 最大化 / 置顶），
         顺手收集出「普通未聚焦窗口」这个集合
第 2 趟  读一次 Z 序链（GetTopWindow → GW_HWNDNEXT），
         给第 1 趟收集到的集合按 Z 序编号 → {窗口: 层级}
第 3 趟  逐个窗口按「层级号」算出目标值，交给缓动动画
```

必须分三趟、不能一趟算完，是因为**先算的窗口不知道后面还有几个普通未聚焦窗口排在它下面**。
三趟全过程都是**只读**的，不写任何 alpha —— 真正把透明度写到屏幕上的只有动画帧。
所以切窗口、最小化、新建窗口导致 Z 序一变，下一轮（≤ 0.15s）就会**整链重算**并平滑过渡。

在 `--list` 体检里可以直接看到每个窗口排第几层：

```
> win_glass-console.exe --list
可管理窗口 3 个   未聚焦目标=50%   聚焦/最大化/置顶目标=90%   全屏固定=100%   渐隐=500ms
判定优先级: 全屏(恒 100%，不受最高值设置影响) > 聚焦 > 最大化 > 置顶 > 悬停 > 普通非聚焦(层叠衰减)
标记 F=全屏 Z=最大化 T=置顶   层=层叠层级(1 起，0=不参与层叠)
层叠衰减：开   第 1~5 层 = 50% / 35% / 25% / 18% / 13%（系数 0.70，下限 5%）
      HWND   目标    层  原因     FZT  ...
 0x000A1234    90%     0  聚焦     ---  ...
 0x000B5678    50%     1  第1层    ---  ...
 0x000C9ABC    35%     2  第2层    ---  ...
```

---

## ✨ 本版变更

### 新增

- **层叠衰减**：普通未聚焦窗口按 Z 序逐层递减（规则见上）。
- **第四个滑块「层衰减系数」**：范围 **0.1 ~ 1.0**、步进 **0.1**、显示**一位小数**，
  与悬停系数滑块复用同一套「整数档位 × 0.1」机制，不引入浮点步进误差。
- **菜单里的「层叠衰减」开关项**：菜单上直接显示第 1~4 层的当前计算值，点一下整体开/关。
- 命令行参数 `--no-layer-decay`（关）与 `--layer-decay-ratio <0.1~1.0>`。
- `--list` 体检新增**「层」列**（`0` = 不参与层叠）与「层叠衰减：开　第 1~5 层 = …」行。
- 纯函数 `round_half_up()` / `layer_pct()` / `z_order_windows()` / `assign_depths()`，
  单测与 `--list` 复用同一份逻辑，避免两处各写一套早晚不一致。

### 变更

- 配置文件新增两个键：`layer_decay`（布尔，默认 `true`）、
  `layer_decay_ratio`（浮点，默认 `0.70`）。**旧配置直接沿用，无需迁移。**
- 判定优先级链末端细化为「普通未聚焦 → 层叠衰减」，不再是单一值。
- 安装包可执行文件的**作者信息**更新为 `Naiqey.千鵺`（此前版本残留旧的作者名）。

---

## ✅ 验证结果

| 测试 | 内容 | 结果 |
| --- | --- | --- |
| `slider_test.py` | 取值量化与夹紧 / x→档位映射 / **离屏真画并用 `GetPixel` 反查** / 配置往返 / 滚轮与点击字段 / 数值输入框 / 菜单项逐项核对 / 悬停系数双向换算 / 最大化≠全屏回归 / **层叠衰减全套（递推、四舍五入、封底、Z 序编号、优先级不被抢、CLI）** | **302 PASS / 0 FAIL** |
| `hover_live_test.py` | **真实桌面 + 真实光标**上的悬停判定与状态判定链，并证明整轮**一个写接口都不调** | **19 PASS / 0 FAIL / 2 SKIP** |
| `menu_e2e_test.py` | 真弹托盘菜单 + 合成鼠标拖动 + 截图，断言滑块数量/尺寸/落盘值 | **20 PASS / 0 FAIL** |
| `menu_live_test.py` | 拖动时**数值文字与进度条真的在重绘**（`BitBlt` 抓像素差异） | **7 PASS / 0 FAIL** |
| `robustness_test.py` | 参数边界 / 零窗口 / 30s 长跑内存与 CPU / 强杀还原 / 托盘 / 优雅退出 | **27 PASS / 0 FAIL** |
| `e2e_test.py` | 真实窗口聚焦 ↔ 失焦切换，实测透明度 100% ↔ 40% | **PASS** |
| `install_test.py` | 沙盒完整走 安装 → 校验 → 卸载 → 清理（用本版安装包实测） | **25 PASS / 0 FAIL** |

本版关键实测（`slider_test.py` 新增断言）：

```
round_half_up(24.5) = 25     round_half_up(17.5) = 18     round_half_up(2.5) = 3
   ← 内建 round() 会给 24 / 18 / 2，所以必须自己实现

base=50% ratio=0.70  →  50 / 35 / 25 / 18 / 13 / 9 / 6 / 5 / 5 …   （第 3 层 24.5→25，第 4 层 17.5→18）
用户原例（聚焦 90%） →  90 / 50 / 35 / 25                      ← 四个窗口
ratio=0.1 连续 20 层 →  最终停在 5%（下限），永远不会到 0

Z 序 [置顶A, 普通B, 聚焦C, 普通D, 最大化E]，普通集合={B,D}
  →  B=第1层  D=第2层        （置顶/聚焦/最大化不占号）
反转 Z 序 →  D=第1层  B=第2层 （层级完全由 Z 序决定）

置顶窗口带 depth=3 → 仍走 90%「置顶」，不被层叠压暗
最大化窗口带 depth=3 → 仍走 90%「最大化」
全屏窗口带 depth=3 → 仍是恒定 100%
```

三个 exe 的版本资源均确认为 `1.6.0.0`，`CompanyName` 为 `Naiqey.千鵺`。

---

## 🧭 在此之前还补上了什么（v1.3.0 / v1.4.0 / v1.4.1 / v1.5.0）

| 版本 | 内容 |
| --- | --- |
| **v1.3.0** | 新增**「悬停半透明」**：鼠标压住的非焦点窗口平滑提亮。只提亮、绝不压暗 —— 全屏/聚焦/最大化/置顶一律不参与。改用 50ms 轮询 `GetCursorPos` + `WindowFromPoint`，**光标没动就直接短路** |
| **v1.4.0** | **最大化 / 置顶窗口视作聚焦**（跟随「聚焦最高透明度」）；**全屏窗口恒定 100%**（独立常量）。新增托盘开关「全屏窗口固定 100%」，`--list` 增加 `F` / `Z` / `T` 标记列 |
| **v1.4.1** | **修复「一切最大化就变 100%」**：根因是 Windows 最大化时会把窗口矩形**撑到屏幕外面**（实测 `(-8,-8,1928,1088)` 对 `(0,0,1920,1080)`）—— 只按"矩形是否盖住屏幕"判，**所有最大化窗口都会被误判成全屏**。修法是 `IsZoomed()` **一票否决** + 矩形判定留 2px 内缩容差 |
| **v1.5.0** | **「悬停插值系数」改为可调滑块**（0.0 ~ 1.0，步进 0.1）：悬停值由写死系数改为 `最低 + (最高 − 最低) × 滑块值`，默认从 0.5 调整为 0.8 |

判定优先级链现在是：

```
全屏（恒 100%，不受「聚焦最高透明度」影响）
  └─ 聚焦（前台窗口）           → 聚焦最高透明度
      └─ 最大化 IsZoomed()      → 聚焦最高透明度
          └─ 置顶 TOPMOST       → 聚焦最高透明度
              └─ 悬停（鼠标压住） → 最低 + (最高 − 最低) × 滑块的系数
                  └─ 普通未聚焦   → 层叠衰减：第 1 层 = 最低值，
                                    之后每层 = 上一层取整显示值 × 层衰减系数（下限 5%）
```

---

## 📋 环境要求

| 项 | 要求 |
| --- | --- |
| 系统 | Windows 10 / 11（**x64**） |
| Python | **不需要**，安装包已含运行时 |
| 管理员权限 | **不需要**（装到用户目录） |
| 其他依赖 | 无（程序只用 Windows 自带接口，纯 `ctypes`） |

---

## ⚠️ 已知限制

- 只支持 Windows；核心依赖 `WS_EX_LAYERED`，其他系统没有对应机制
- 部分**独占全屏**或**硬件加速自绘**的程序（某些游戏、播放器）不响应整窗透明度，属系统限制
- **全屏窗口默认接管并锁在 100%**；若某些全屏程序不喜欢被接管，用 `--skip-fullscreen`
  让它们完全不参与（程序会原样保留其透明度与扩展样式）
- 部分 **Electron / Chromium** 应用自带分层透明度，默认会**记录其原值并在退出时还原**；
  也可用 `--skip-foreign-layered` 直接跳过它们
- **层叠层级用的是"顶层窗口"的 Z 序**：如果某个应用内部有多个独立顶层窗口，
  它们会被当作彼此独立的层（这是符合直觉的，因为它们在屏幕上确实互相遮挡）
- 若在用 **StartAllBack / ExplorerPatcher / Windhawk** 等外壳增强工具，它们会挂钩菜单代码，
  可能干扰自绘菜单项（滑块拖不动时可先在干净系统上验证）
- 装到用户目录，因此**只对当前用户生效**；多用户环境需各自安装
