# CursorLock

[English](#english) | [简体中文](#简体中文)

<a id="简体中文"></a>
## 简体中文

CursorLock 是一款适用于 Windows 的鼠标限制工具，主要用于多显示器环境。它可以在指定游戏窗口处于前台时，将鼠标限制在该游戏所在显示器的完整区域内，避免全屏游戏过程中鼠标意外移动到其他显示器。

### 功能

- **自动锁定**：指定的游戏窗口获得前台焦点时，自动将鼠标限制在游戏所在显示器。
- **自动释放**：通过 Alt+Tab 或切换到其他窗口后，自动解除鼠标限制。
- **自动恢复**：重新切回指定游戏窗口时，自动恢复鼠标限制。
- **自定义快捷键**：可录制并设置全局锁定/解锁快捷键，支持 Ctrl、Alt、Shift 等组合键，默认快捷键为 **F11**；设置会保存。
- **多显示器支持**：根据游戏窗口所在的显示器进行限制，支持横屏、竖屏以及位于主显示器左侧或上方的屏幕。
- **可调整窗口大小**：拖动主窗口右下角即可调整窗口尺寸，窗口内容会随尺寸变化调整布局。
- **中英文界面**：点击标题栏中的语言按钮，在简体中文和英文之间切换。
- **黑/白主题**：点击标题栏中的主题按钮，在深色和浅色主题之间切换，选择会自动保存。
- **项目入口**：点击主界面底部的 GitHub 按钮，访问本项目仓库。

### 使用方法

1. 启动 CursorLock。
2. 在输入框中填写游戏窗口标题，点击 **添加窗口到列表**；也可以点击 **查找**，从当前运行的窗口中选择。
3. 让 CursorLock 保持在系统托盘中运行。
4. 当列表中的游戏窗口处于前台时，鼠标会被限制在该窗口所在显示器的完整区域。
5. 切换到其他窗口时，鼠标限制会自动解除；切回游戏后自动恢复。
6. 点击底部快捷键旁的 **更改**，然后按下想要使用的按键组合；按 **Esc** 取消录制。默认快捷键为 **F11**。快捷键用于手动覆盖自动锁定行为。

> 注意：程序根据窗口标题匹配目标窗口。若游戏窗口标题发生变化，需要重新添加对应标题。

### 界面操作

- **语言按钮**：切换简体中文/英文界面。
- **主题按钮**：切换深色/浅色主题。
- **快捷键更改**：点击底部的更改按钮并按下新的快捷键，可使用 Ctrl、Alt、Shift 等组合键。若快捷键已被其他程序占用，程序会提示注册失败。
- **右下角缩放区域**：拖动以调整主窗口大小。
- **GitHub**：打开本项目的 GitHub 页面。
- **开机时启动**：勾选后将程序加入当前 Windows 用户的启动项。

### 系统要求

- Windows 10 / Windows 11
- .NET Framework 4.8

### 从源码构建

项目使用 Windows Forms，目标框架为 **.NET Framework 4.8**。

可使用 Visual Studio 2022 或 Visual Studio Build Tools，并安装 .NET 桌面开发相关组件后打开 `CursorLock.sln`，选择 `Release` 配置进行构建。

<a id="english"></a>
## English

CursorLock is a Windows utility for multi-monitor setups. It confines the mouse cursor to the full monitor area containing a configured game window while that window is in the foreground.

### Features

- **Automatic locking:** confines the cursor to the game’s monitor when the configured window becomes the foreground window.
- **Automatic release:** releases the cursor when you switch to another window, including with Alt+Tab.
- **Automatic restore:** reapplies the cursor restriction when you return to the game.
- **Custom global hotkey:** record a shortcut to toggle cursor locking. Modifier combinations such as Ctrl, Alt, and Shift are supported; the default is **F11**.
- **Multi-monitor support:** supports landscape and portrait monitors, including monitors positioned to the left of or above the primary display.
- **Resizable window:** drag the bottom-right corner of the main window to resize it; the layout adjusts with the window.
- **Bilingual interface:** use the language button in the title bar to switch between Simplified Chinese and English.
- **Dark/light themes:** switch between dark and light appearance using the theme button. The choice is saved.
- **Project link:** click the GitHub link in the main window to open this repository.

### Usage

1. Launch CursorLock.
2. Enter the exact game window title and click **Add window to list**, or click **Find** to select a running window.
3. Keep CursorLock running in the notification area.
4. When the configured game is in the foreground, the cursor is confined to the full area of that game's monitor.
5. Switching to another window releases the cursor; returning to the game restores the restriction.
6. Click **Change** beside the hotkey label, then press your preferred key or key combination. Press **Esc** to cancel recording. The default shortcut is **F11**.

> Note: CursorLock matches windows by title. If a game's window title changes, add the updated title to the list.

- **Theme button:** switch between dark and light themes.
- **Hotkey Change:** record a new global shortcut. Ctrl, Alt, and Shift combinations are supported. If another application already uses the shortcut, CursorLock will report that registration failed.

### Requirements

- Windows 10 / Windows 11
- .NET Framework 4.8

### Build from source

CursorLock is a Windows Forms application targeting **.NET Framework 4.8**. Open `CursorLock.sln` in Visual Studio 2022 or Visual Studio Build Tools with the .NET desktop build tools installed, select the `Release` configuration, and build the solution.
