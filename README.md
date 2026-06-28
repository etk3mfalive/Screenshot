# ScreenPen — Windows 屏幕画笔工具

即时屏幕标注工具。按下快捷键唤出全屏透明画布，在桌面任意位置绘制标注，支持多种笔刷、撤销重做、多页面切换、PDF 导出。

> 开发环境：Windows 11 · .NET 8 · WPF · C#

<img width="400" height="300" alt="8bac8f45-2bf6-4999-b5fc-38b1c6189b91" src="https://github.com/user-attachments/assets/8a0d3668-7a64-4aa4-84ee-723083d6a805" />


---

## 功能

### 画笔系统

| 笔刷 | 效果 | 说明 |
|------|------|------|
| ✏️ 圆珠笔 | 实心线条 | 默认笔刷，Chaikin 平滑算法使笔触圆润自然 |
| 🖊 荧光笔 | 半透明宽线条 | 叠加加深效果，适合高亮重点 |
| ✒️ 钢笔 | 实心线条 | 备用笔刷 |
| ✐ 铅笔 | 实心线条 | 备用笔刷 |

- **贝塞尔平滑**：鼠标采样点经 Chaikin 三次迭代平滑后再连线，消除折线感
- **非线性笔刷大小**：滑块 0-100% 通过二次曲线 `(x/100)² × 50` 映射到 0.5-50px，细端精细可调，粗端变化快
- **颜色系统**：5 种预设颜色（🔴红 🟡黄 🔵蓝 🟣紫 ⚫黑），支持通过完整色谱面板添加自定义颜色

### 橡皮擦

- 红色半透明圆形光标，直观显示擦除范围
- 按住左键拖动连续擦除，划过之处所有笔划即时删除
- `Ctrl + 滚轮` 调整橡皮擦大小

### 页面管理

- 新建页面创建空白标注页，多页独立标注互不干扰
- **工具栏页码显示**：多页时显示 `◀ 2/3 ▶`，点击箭头翻页
- **数字键快速跳转**：按 `1`-`0` 分别跳转到第 1-10 页
- `Ctrl + Shift + N` 新建页面

### 撤销 / 重做

- 支持 50 步撤销深度（可在设置中修改）
- 每一步操作（画线、删除、清空）均可撤销

### 右键穿透

- 在标注窗口上**按住右键**：窗口临时隐藏，可操作底层桌面
- 松开右键：窗口恢复，继续标注，背景实时更新

### 导出

| 操作 | 方式 |
|------|------|
| 导出全部页面 PDF（默认） | 工具栏 📑 按钮 / `Ctrl + Shift + S` / 托盘菜单 |
| 导出当前页 PDF | `Shift + 点击` 📑 按钮 / 托盘菜单 |
| 截图到剪贴板 | 工具栏 📋 按钮 / `Ctrl + Shift + C` |

> PDF 为白色背景 + 纯笔迹，不含桌面截图

### 设置

- 所有快捷键可自定义录制
- 启动最小化到系统托盘
- 开机自启

---

## 快捷键一览

| 操作 | 默认快捷键 |
|------|-----------|
| 唤起/隐藏标注窗口 | `Ctrl + D` |
| 新建页面 | `Ctrl + N` |
| 撤销 | `Ctrl + Z` |
| 重做 | `Ctrl + Y` |
| 橡皮擦模式（切换） | `Ctrl + E` |
| 截图到剪贴板 | `Ctrl + S` |
| 导出全部页面 PDF | `Ctrl + Shift + S` |
| 退出应用 | `Ctrl + Shift + Q` |
| 增大/减小笔刷或橡皮 | `Ctrl + 滚轮` |
| 切换数字页 1-10 | `1` `2` … `9` `0` |
| 上一页/下一页 | 工具栏 `◀` `▶` |
| 隐藏窗口 | `Esc` |

> 所有快捷键在设置面板中均可修改。设计原则：避让 VS Code、浏览器等常用软件快捷键冲突。

---

## 技术架构

```
ScreenPen/
├── App.xaml/.cs               # 单实例启动
├── MainWindow.xaml/.cs        # 全屏透明叠加窗口
├── SettingsWindow.xaml/.cs    # 设置面板
├── Models/
│   ├── Enums.cs               # BrushType, ToolType 枚举
│   ├── Stroke.cs              # 笔划数据 + 贝塞尔平滑
│   └── PageModel.cs           # 页面模型
├── Services/
│   ├── HotkeyService.cs       # P/Invoke RegisterHotKey 全局热键
│   ├── TrayService.cs         # NotifyIcon 系统托盘
│   ├── ScreenCaptureService.cs # 多屏截图（仅导出用）
│   ├── SettingsService.cs     # JSON 配置读写
│   └── PdfExportService.cs    # 最小化 PDF 生成 + 剪贴板
└── Controls/
    ├── DrawCanvas.cs          # 自定义画布（Path 子元素渲染）
    ├── Toolbar.xaml/.cs       # 浮动工具栏（含页码、翻页）
```

### 关键技术点

- **透明窗口鼠标穿透**：WPF `AllowsTransparency` 窗口会透传鼠标事件。使用 `Background="#01000000"`（肉眼不可见但 WPF 视为实心）拦截事件
- **全局热键**：P/Invoke `RegisterHotKey` + `WndProc` 挂钩 `WM_HOTKEY`
- **贝塞尔平滑**：Chaikin 细分算法（3 次迭代），将采样点转为光滑折线
- **DPI 感知**：使用 `SystemParameters.VirtualScreen*`（WPF DIP 坐标）代替物理像素
- **笔划渲染**：每条笔划生成独立的 `System.Windows.Shapes.Path` 子元素，而非 `OnRender` 绘制，确保可见性和可操作性
- **非线性笔刷**：滑块百分比通过二次幂函数映射到实际像素，细端精度高，粗端变化快

---

## 开发感想

这个项目最初还是出于自己看电脑文字涂涂画画的旧习惯——"有没有一个轻量级的工具，能让我在桌面上随手画个图或者标注一下？"市面上的截图工具要么快捷键不好，要么不支持原页面查看和 PDF 导出。于是决定自己写。

开发过程中有不少技术栈：

**WPF 透明窗口的坑**：`AllowsTransparency="True"` 的窗口会把完全透明区域的鼠标事件直接穿透到底层桌面。卡了很久，最后用 `Background="#01000000"` 这个 trick 解决——几乎完全透明，但 WPF 认为它是"实心"的，从而拦截事件。

**贝塞尔曲线段的问题**：一开始想用 `PolyBezierSegment` 实现平滑笔触，但它要求 3 的倍数个点，代码传了 2 的倍数导致几何无效、笔迹不可见。改用 `PolyLineSegment` + Chaikin 平滑，效果反而更好。

**DPI 缩放的坑**：`Graphics.CopyFromScreen` 返回物理像素，WPF 使用设备无关像素，高分屏上窗口大小直接错位。改用 `SystemParameters` 自动适配 DPI 后解决。

**从截图到实时桌面**：最初设计是截图屏幕作为背景标注。后来意识到用户想要的是在实时桌面上画画，保存时导出白板。于是完全去掉截图逻辑，改为全透明叠加。

**从 OnRender 到 Path 子元素**：最初用 `OnRender` 绘制笔划，屏幕上看不到。排查后发现 WPF 渲染管线在某些情况下不触发 `OnRender`。改用给 Canvas 添加 `Path` 子元素后，不仅可见性解决了，橡皮擦（删子元素）和撤销重做也更加直观。

写这个项目最大的体会是：**GUI 编程中，显示在屏幕上的每一个像素都有它的道理，看不见的 bug 往往藏在那些"透明"的地方。** 也算是自己Vibe的第一个小项目了。

---

## 开发工作流全记录

### 阶段 1：核心骨架
- `dotnet new wpf` → 全屏透明窗口 → 透明穿透用 `#01000000` 解决 → 左键画右键穿透

### 阶段 2：笔刷与交互
- 4 种笔刷 + Chaikin 平滑 → PolyBezierSegment 点数错误→改用 PolyLineSegment
- OnRender 不触发→改用 Path 子元素渲染
- 托盘 + 全局热键 P/Invoke + 5 色面板

### 阶段 3：编辑与导出
- Undo/Redo 50 步 + 橡皮擦连续拖动 + 多页面 `◀ 2/3 ▶` + 数字键翻页
- 最小化 PDF 生成 + 剪贴板 + 设置面板

### 阶段 4：打磨
- DPI 缩放：物理像素→SystemParameters DIP
- 截图背景→实时透明桌面
- 笔刷非线性：`(x/100)² × 50`
- 快捷键精简：Ctrl+D/N/E/S

### 阶段 5：图标与发布
- 程序化生成→用户 PNG→手动 ICO 头+PNG 数据
- 10 个 commit 推送到 GitHub

### commit 历史
```
c47a6ef Fix icon: proper ICO wrapper with 256x256 PNG data
1595f96 Use user-provided PNG as app icon
c175cf7 Brighter app icon: coral-to-orange gradient + white pen
adc6f3d Fix toolbar tooltips, add app icon (blue circle + white pen)
d888ebd Sync hotkey defaults with user config: Ctrl+D/N/E/S
1bec002 Update README with full feature summary & latest improvements
cc1ae10 Add README with features, shortcuts, architecture & dev notes
3c89f36 Initial commit: ScreenPen - WPF screen annotation tool
```

### 踩坑清单
| 坑 | 解决 |
|----|------|
| 透明窗口鼠标穿透 | `Background="#01000000"` |
| PolyBezierSegment 点数不对 | PolyLineSegment |
| OnRender 不触发 | Path 子元素 |
| DPI 坐标错位 | SystemParameters |
| 橡皮擦只删一下 | 按住设 _isDrawing=true |
| ICO 126 字节空文件 | 手动写 ICO 头 + PNG |

---

## License

MIT
