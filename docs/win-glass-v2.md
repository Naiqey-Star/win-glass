# WinGlass v2.0.22 — live backdrop engine

Background transmission eases from 0% to the selected value over 300 ms on attachment. Moving the slider takes effect immediately. Glass overlays and settings use tool windows to stay out of Alt+Tab and the taskbar. Reopen settings from the tray. On solid backgrounds, high-contrast strokes now render separately from feathering and shadows to keep text and icons clear when blur or transparency changes.

窗口应用玻璃效果时，背景透出比例在 300 毫秒内从 0% 平滑过渡到设定值，手动调节即时生效。玻璃层与设置面板从 Alt+Tab 和任务栏隐藏。通过托盘菜单打开设置，关闭面板后继续在后台运行。纯色背景下，高对比度笔画与羽化、柔影分开合成，减少调整模糊和背景透出比例时文字与图标变淡的问题。

## 下载与启动 / Getting started

- Windows 11 **x64** (`.NET Framework 4.8`) and **ARM64** (`.NET Framework 4.8.1`, built into Windows 11 22H2+). Windows 11 officially supports x64 and ARM64 only (32-bit x86 was dropped). Note: the ARM64 binary is cross-compiled and PE/CLR-header verified on x64 hardware and awaits physical ARM64 device confirmation. Win10 and earlier builds are not validated for this engine.
- Download the [v2.0.22 executable (`x64` or `arm64`) and matching SHA-256 checksum](../v2/releases/) or check the [releases page](https://github.com/Naiqey-Star/win-glass/releases). This is a portable executable, not the v1.x installer.
- Fully exit any previous WinGlass or GlassAuto version first. Run the new executable from a stable location as a normal user. It starts in the tray and registers its executable path for startup in the current user's Run key; removing or moving the file requires updating or removing that startup entry. No administrator access is needed for ordinary windows.
- Use the tray menu to pause/resume, open the panel, or fully exit. The global shortcut defaults to F1. In the panel choose **更改快捷键** to record a combination or select one key with optional Ctrl, Alt, Shift and Win modifiers. Save to apply immediately, clear to disable, or restore F1. Windows may reserve certain shortcuts. If registration fails, your previous binding stays in place. A bare letter or number may interfere with typing.
- Defaults are Auto, blur enabled at **30%** (native DWM `HostBackdropBrush` with zero extra blur), and 25% background transmission. Adjusting the blur slider from **30% to 100%** smoothly adds extra Gaussian blur up to the compositor limit (`250.0f`); unchecking the blur toggle disables blur and the slider. Enable experimental text and icon protection to show tolerance, feathering and shadow controls. WinGlass saves changes under `HKCU\Software\WinGlass\Auto` in the `AppearanceV2` value (automatically migrating legacy `AppearanceV1`). No image or cover detection runs.
- Live lower windows retain transparency. The blur follows window corners and refreshes during animations, even when the pointer stops. This may increase GPU usage.

### 中文简明说明

1. 下载 [v2.0.22 便携版（`x64` 或 `arm64`）及 SHA-256 校验值](../v2/releases/)，或查看 [Releases](https://github.com/Naiqey-Star/win-glass/releases)。支持 Windows 11 **x64**（`.NET Framework 4.8`）与 **ARM64**（Windows 11 22H2+ 内置 `.NET Framework 4.8.1`）；ARM64 版已在 x64 环境交叉编译并通过 PE/CLR 头校验，尚未在实体 ARM64 设备上实机验证。Windows 11 已不再支持 32 位 x86，不要当作 v1.x 的安装包使用。
2. 先完全退出任何旧 WinGlass / GlassAuto，再将新版放在固定目录运行。它常驻托盘，并将当前路径注册为本用户的开机启动项；改变目录时需要更新该项，若不再使用，应在启动应用设置中关闭或删除对应启动项。
3. 托盘菜单支持暂停、打开面板、完全退出。全局暂停与恢复默认为 F1。打开主面板，点击 **更改快捷键**，可录制组合键，或勾选 Ctrl、Alt、Shift、Win 并选择一个主键。点击保存后立即生效。清除和恢复 F1 也需要保存。系统保留或已被占用的组合无法注册时，原绑定保持不变。单独绑定字母或数字可能影响打字。
4. 默认自动判断背景类型，开启背景模糊 **30%**（直接使用系统 DWM 自带模糊，不额外叠加模糊），背景透出 25%。模糊滑块范围为 **30%–100%**，调高时平滑叠加额外高斯模糊（最高至 `250.0f`）；取消勾选“启用背景模糊”可关闭模糊并禁用滑块。勾选“保护文字和图标（实验性）”后才显示底色容差、边缘羽化和柔影强度。程序不识别图片或封面。设置自动保存在当前用户的 `HKCU\Software\WinGlass\Auto` 下，值名为 `AppearanceV2`（会自动迁移旧版 `AppearanceV1`）。
5. 叠放窗口保留下层透明效果，模糊区域跟随窗口边角。鼠标静止时也会刷新背景以减少动画色块，可能增加 GPU 占用。

## Design / 设计

The new engine renders ordinary backdrop mode via Windows 11's native `Windows.UI.Composition` `HostBackdropBrush` and `GaussianBlurEffect` (`DWMWA_USE_HOSTBACKDROPBRUSH`) with rounded-rectangle geometry clipping, falling back automatically to DirectComposition if transparency effects are disabled or initialization fails. Experimental foreground protection continues to use DWM shared thumbnails with a separate foreground path using local contrast and color differences without scanning for artwork. This architecture reproduces changes in the actual underlying windows while the target stays in use. Attachment follows an event-driven discovery path with a bounded retry and short fallback scan. The first content frame must exist before safe sampling; a zero-latency blur before that frame is not guaranteed.

新版普通模式改用 Windows 11 原生 `Windows.UI.Composition` `HostBackdropBrush` 与 `GaussianBlurEffect`（配合 `DWMWA_USE_HOSTBACKDROPBRUSH` 与原生圆角几何裁切），在系统关闭透明效果或初始化失败时自动回退到 DirectComposition 路径。实验性前景保护仍由 DWM 共享缩略图构建实时下层场景，并通过颜色差异和局部对比度保留文字与图标，不依赖静态壁纸截图作为背景。

新窗口需连续可见 100 毫秒才参与玻璃效果和背景取样，隐藏后重新计时。应用内部绘制的元素没有独立窗口，不能单独过滤。

New windows need 100 ms of continuous visibility before attachment or backdrop inclusion. This filter cannot identify elements drawn inside an existing window.

### Adaptive tracking / 自适应跟随

WinGlass waits for the Windows compositor clock on a background thread. While glass is active, the timer takes over after 65 ms without signals. WinGlass coalesces location events for the target and its live lower windows. Moving a layer reuses its thumbnail. Resizing a lower window replaces just that layer when possible. The fallback timer requests 15 ms during movement and for 180 ms afterwards. With the pointer still and no entrance animation it returns to 24 ms. The 125 ms desktop scan handles changes in the window list. Actual display timing depends on Windows and the GPU.

玻璃生效时，程序在后台等待 Windows 桌面合成器的时钟信号。连续 65 毫秒未收到信号时由计时器接管。拖动、缩放或用键盘移动窗口时，程序合并连续的位置通知，按最新坐标对齐。平移时复用已有画面，下层窗口缩放时尽量只替换这一层。移动中及停下后的 180 毫秒内，备用检查间隔为 15 毫秒。指针静止且没有入场动画时恢复到 24 毫秒。每 125 毫秒仍会核对窗口列表。以上为请求的检查间隔，实际显示帧率取决于系统和显卡。

## Known limitations / 已知限制

- The shared-thumbnail entry point (#147) is not a public Windows API. Future Windows builds or composition changes may affect compatibility.
- Universal pixel-perfect segmentation is not guaranteed. Text antialiasing, artwork, transparent interfaces, and some GPU-rendered applications can yield imperfect foreground protection.
- Protected, inaccessible, fullscreen, tool or special overlay windows may be excluded. A hard process kill or OS crash is different from orderly pause/exit and cannot guarantee restoration.
- The v1.x Python app's dynamic focus/cascade/hover policies, customizable keyboard shortcuts and multilingual interface are not all implemented in the new engine. If those features are important, keep using the legacy release until migrated. Do not run both engines concurrently.

- DWM 共享缩略图 (#147) 为未公开接口，未来的 Windows 版本可能改变其行为。
- 尚不能保证所有应用像素级准确分离前景；字体抗锯齿、图片、半透明界面、或 GPU 自绘应用都可能带来不完美的识别效果。
- 全屏、高权限、受保护或特殊工具窗口可能被跳过。强制结束进程或系统崩溃与正常暂停/退出不同，无法保证还原。
- v1.x 的焦点/层叠/悬停透明度规则、可自定义热键和多语言界面并未全部迁移。如果依赖上述功能，可以继续使用旧版，切勿同时运行。

## Build from source / 源码构建

Open PowerShell in the repository root:

```powershell
.\v2\build.ps1
.\v2\dist\WinGlass.Tests.exe --pure
.\v2\dist\WinGlass.Tests.exe --panel
.\v2\dist\WinGlass.Tests.exe --stack-flicker
.\v2\dist\WinGlass.Tests.exe --flicker
```

`.\v2\build.ps1` automatically builds both `x64` and `arm64` (`-Architecture all|x64|arm64`) and validates PE headers (`0x8664` / `0xAA64`, `0x020B`) when Visual Studio Build Tools Roslyn `csc.exe` is installed; otherwise it falls back to the built-in 64-bit .NET Framework compiler for `x64`. Tests create only isolated Windows test fixture windows; no normal startup registration or global hotkey scan should be performed. The visual checks need a visible interactive desktop and can report an unverified result when screen pixels are occluded. See the release notes for the exact observed test results.

`.\v2\build.ps1` 在检测到 Visual Studio Build Tools 的 Roslyn `csc.exe` 时会自动同时构建 `x64` 与 `arm64`（支持 `-Architecture all|x64|arm64`）并校验 PE 头（`0x8664` / `0xAA64`、`0x020B`）；否则回退使用系统 64 位 .NET Framework 编译器仅构建 `x64`。测试使用独立窗口，不启动正常托盘程序或修改开机启动项。像素视觉测试需要可见桌面；若窗口遮挡，可能无法验证。具体测试结果见发行说明。

## License / 许可

The repository's existing all-rights-reserved policy is unchanged. / 保持原仓库既有保留所有权利的许可声明，不改变授权范围。
