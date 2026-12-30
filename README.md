# 拾影 Shiying

把公开视频和中英文字幕保存到本机，方便离线听力练习、跟读和复习。拾影是一款 Windows 桌面工具，可以一次粘贴多个 YouTube、哔哩哔哩和抖音的单条视频链接。

**[首次使用 · 下载 Windows x64 压缩包](https://github.com/yangzhi-dl/Shiying/releases/latest/download/Shiying-Windows-x64.zip)**　·　[只下载 EXE](https://github.com/yangzhi-dl/Shiying/releases/latest/download/Shiying.exe)　·　[最新版本说明](https://github.com/yangzhi-dl/Shiying/releases/latest)　·　[所有版本](https://github.com/yangzhi-dl/Shiying/releases)　·　[更新日志](CHANGELOG.md)

![拾影主界面，左侧可粘贴链接和查看下载队列，右侧可选择画质、字幕和保存位置](docs/shiying.png)

## 第一次使用

从 `v1.0.1` 开始，Windows 主程序和压缩包统一使用 Shiying 命名。旧版下载链接见[按版本下载](#按版本下载)。

推荐 Windows 10 / 11 x64 和 .NET Framework 4.8。日常使用无需安装 Python 或 Visual Studio，也无需申请 API 密钥。

1. 下载并解压 **Shiying-Windows-x64.zip**。包内有主程序、首次配置脚本、使用说明和许可证。GitHub 自动提供的 `Source code` 压缩包供开发者使用。
2. 双击 **Setup.cmd**，用普通用户权限运行。它会检查 yt-dlp、FFmpeg、FFprobe 和 Deno，缺少组件时按 `Y` 才会通过 WinGet 安装。首次安装需要联网。
3. 双击 **Shiying.exe**，每行粘贴一个链接或含网址的分享文本。按 `Ctrl + Enter` 预览，或直接点「开始下载」。
4. 默认保存到当前用户桌面的 **英语资料** 文件夹。点右下角「打开文件夹」查看结果，也可在下载前更改位置。

如果电脑已配置好这些组件，直接下载单独的 **Shiying.exe** 即可。发行文件不内置第三方下载引擎。

## 用视频练习英语

默认选中 **MP4、1080p、英文和中文**。想在同一画面看两种语言，下载前再勾选「另存一份中英双语字幕」。例如，下载一个名为 Lesson 的视频，目录里可能会出现以下文件。

| 文件示例 | 用法 |
| --- | --- |
| `Lesson.mp4` | 先关掉字幕听一遍，再对照字幕复习 |
| `Lesson.en.srt` | 载入英文字幕，逐句跟读 |
| `Lesson.zh.srt` | 单独查看中文释义 |
| `Lesson.en-zh.srt` | 两种字幕都可用时额外生成，英文在上、中文在下 |

字幕以独立 SRT 文件保存，可拖进播放器。拾影优先选人工字幕，缺少时可尝试平台提供的自动字幕或译文。拾影本身不翻译。两种字幕的原始时间轴有偏差时，双语字幕也可能不同步。没有字幕仍可保存视频。

- **画质**按短边匹配，适用于横屏和竖屏。只接受 1080p 时，请取消「缺少所选画质时自动降档」。
- **格式**还可选 WebM 和 MP3。WebM 可能需要转码，MP3 以 192 kbps 输出。
- **队列**依次处理单条视频，支持暂停、继续和重试。退出后队列不保留。重新添加相同链接并使用相同的格式、画质和目录可尝试续传。新任务使用下载目录中的 `.Shiying` 临时文件夹。续传旧版本的任务时，请保留原有临时文件。

## 按版本下载

| 版本 | 首次使用 | 已有组件 | 校验 |
| --- | --- | --- | --- |
| [v1.0.1](https://github.com/yangzhi-dl/Shiying/releases/tag/v1.0.1) | [Windows x64 ZIP](https://github.com/yangzhi-dl/Shiying/releases/download/v1.0.1/Shiying-Windows-x64.zip) | [Shiying.exe](https://github.com/yangzhi-dl/Shiying/releases/download/v1.0.1/Shiying.exe) | [SHA-256](https://github.com/yangzhi-dl/Shiying/releases/download/v1.0.1/SHA256SUMS.txt) |
| [v1.0.0](https://github.com/yangzhi-dl/Shiying/releases/tag/v1.0.0) | [Windows x64 ZIP](https://github.com/yangzhi-dl/Shiying/releases/download/v1.0.0/StudyDrop-Windows-x64.zip) | [独立 EXE](https://github.com/yangzhi-dl/Shiying/releases/download/v1.0.0/StudyDrop.exe) | [SHA-256](https://github.com/yangzhi-dl/Shiying/releases/download/v1.0.0/SHA256SUMS.txt) |

需要保留某个版本时，选带版本号的链接。校验下载文件时，在下载目录打开 PowerShell，将以下命令的结果与同版本的 `SHA256SUMS.txt` 对照。

```powershell
Get-FileHash .\Shiying-Windows-x64.zip -Algorithm SHA256
```

## 常见问题

**提示缺少组件或管理员上下文错误？** 关闭管理员窗口，用普通权限重新运行 `Setup.cmd`。如果找不到 WinGet，请安装或更新 [应用安装程序](https://learn.microsoft.com/zh-cn/windows/msix/app-installer/install-update-app-installer)。也可在普通 PowerShell 中按需安装缺少的组件。

```powershell
winget install --source winget --id yt-dlp.yt-dlp --exact
winget install --source winget --id yt-dlp.FFmpeg --exact
winget install --source winget --id DenoLand.Deno --exact
```

重新打开拾影，将鼠标悬停在右上角的组件状态上查看路径。手动安装时，请把工具目录加入 `PATH`，并让 FFmpeg 和 FFprobe 位于同一个目录。

**引擎就绪，仍然无法下载？** 先用浏览器确认该视频可公开访问。短链接失败时换用单条视频的完整网址，或更新下载引擎后重开拾影。

```powershell
winget upgrade --source winget --id yt-dlp.yt-dlp --exact
```

平台的登录要求、地区限制、限流和接口变动都可能影响可用性。拾影不自动读取浏览器登录信息，也不会批量抓取整个频道或播放列表。请遵守平台规则，只下载有权保存的内容。

## 从源码构建

在 Windows x64 上双击仓库根目录的 `build.cmd`，或在 PowerShell 运行 `.\build.ps1`，生成根目录下的 `Shiying.exe`。项目使用 C#、WPF 和 .NET Framework，自带构建脚本。

开发测试还需要 Python 3.8+ 和上述下载组件。以下命令使用本机生成的视频及字幕样本，最后两步需要图形桌面。

```powershell
.\build.ps1 -Mode test
python -X utf8 .\qa\mock.py
.\build.ps1 -Mode preview
.\qa\preview.exe
python -X utf8 .\qa\mock.py gui
```

发布前运行 `.\package.ps1 -ExpectedTag v1.0.1`，脚本会核对程序集版本，并将 EXE、ZIP 和 SHA-256 清单放入 `dist\v1.0.1\`。其他版本请替换标签。详见[发布步骤](docs/RELEASING.md)。

## 许可与致谢

拾影源码使用 [MIT 许可证](LICENSE)。感谢 [yt-dlp](https://github.com/yt-dlp/yt-dlp)、[FFmpeg](https://ffmpeg.org/) 和 [Deno](https://deno.com/)。这些独立安装的组件遵循各自的许可证。

[使用说明](distribution/使用说明.txt)　·　[反馈问题](https://github.com/yangzhi-dl/Shiying/issues)
