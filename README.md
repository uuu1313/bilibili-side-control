# Bilibili Side Control (B站侧键暂停)

一个专为 PC 端 Bilibili 用户设计的轻量级悬浮浏览器，核心功能是**支持使用鼠标侧键控制视频播放/暂停和后退**，特别适合在全屏游戏或多任务处理时使用，主要用来跟原神攻略，可以随时暂停快退，没有切屏烦恼，因为懒所以做出来的小工具，其他大世界游戏同理。

## 🎯 核心功能

*   **鼠标侧键控制**：
    *   **侧键 1 (XButton1)**：播放 / 暂停视频。
    *   **侧键 2 (XButton2)**：快退视频（默认 5 秒，可设置）。
*   **状态记忆**：自动记住上次的窗口位置、大小以及最后播放的视频链接，下次启动一键恢复。
*   **智能自动全屏**：
    *   视频加载完成后自动尝试进入网页全屏模式，沉浸式观看。
    *   **智能防打扰**：在合集连播切换集数时，自动保持全屏状态，不会重复触发全屏逻辑，确保观看体验流畅不闪烁。
*   **收藏夹功能**：
    *   支持一键收藏当前攻略视频，方便快速回看。
    *   提供便捷的收藏列表弹窗，支持快速跳转和管理（删除）收藏项。
*   **极简界面优化**：
    *   全新设计的工具栏，布局更紧凑。
    *   无边框设计，支持置顶显示，尽可能减少对主屏幕的干扰。
*   **WebView2 内核**：基于 Microsoft Edge WebView2，享受原汁原味的 B 站 Web 端体验，支持登录、弹幕等所有功能。
*   **便携/安装双模式**：支持单文件便携运行（配置随身带），也支持作为固定应用安装（配置存入系统目录）。

## 📥 下载与安装

### 方式一：下载发布版 (推荐)
1.  前往 [Releases](../../releases) 页面下载最新的 `OverlayBrowser.exe`。
2.  直接运行即可。
    *   *注意：如果你的电脑未安装 Microsoft Edge WebView2 Runtime（Win10/11 通常已预装），程序首次运行时会自动提示并引导安装。*

### 方式二：自行构建
如果你需要自行修改代码或编译：
1.  安装 **.NET 8 SDK**。
2.  克隆本项目。
3.  运行构建命令：
    ```bash
    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
    ```

## ⚙️ 设置与配置

程序默认将配置文件 `Config.json` 存储在 `%LocalAppData%\OverlayBrowser\` 目录下。
如果你希望制作便携版（例如放在 U 盘里），只需在 `OverlayBrowser.exe` 同级目录下手动创建一个名为 `Config.json` 的文件，程序将优先读取该文件。

### 默认按键映射
*   **播放/暂停**：鼠标侧键 1 (映射为键盘 `~` 键)
*   **快退**：鼠标侧键 2 (映射为键盘 `0` 键)

*可以在程序界面点击“设置”按钮修改按键映射及快退步长。*

## 🛠️ 技术栈
*   **语言**：C# (.NET 8)
*   **UI 框架**：WPF (Windows Presentation Foundation)
*   **浏览器内核**：Microsoft WebView2 (Edge Chromium)
*   **钩子技术**：使用低级键盘/鼠标钩子 (Low-level Hooks) 实现全局热键拦截。

## 📝 开发说明
*   `MainWindow.xaml`：主界面逻辑，处理 WebView2 初始化及窗口状态。
*   `HotkeyManager.cs`：全局钩子管理，负责拦截鼠标侧键并转换为键盘快捷键发送给 WebView。
*   `Actions.cs`：封装了对 B 站播放器的控制逻辑（目前通过模拟按键实现）。

## 📄 License
MIT License
