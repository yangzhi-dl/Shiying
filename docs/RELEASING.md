# 发布 Windows 版本

每个稳定版本使用独立的 Git 标签及 GitHub Release。标签格式为 `v主版本.次版本.修订号`。发行文件名固定，完整下载地址由标签和文件名共同确定。

## 1. 核对版本与测试

1. 同步更新 `src/App.cs` 中的 `AssemblyVersion` 和 `src/app.manifest` 中的 `assemblyIdentity` 版本，末位保留为 0。例如 `1.1.0.0` 对应 `v1.1.0`。
2. 检查 `distribution/使用说明.txt` 中的版本和操作步骤，更新 [更新日志](../CHANGELOG.md) 与 [README](../README.md) 的下载表。为新版本添加一行，保留以前的固定链接。`v1.0.1` 起统一使用下方的附件名，`v1.0.0` 保留原始附件。
3. 按 README 运行本地测试。检查截图、测试数据和配置，避免提交本地用户名、Cookie、个人链接或编译产物。

## 2. 在 Windows 上打包

在仓库根目录运行以下 PowerShell 命令。示例使用 `v1.1.0`，实际发布时替换为目标版本。

```powershell
$tag = 'v1.1.0'
.\package.ps1 -ExpectedTag $tag
Get-Content ".\dist\$tag\SHA256SUMS.txt"
```

如果标签与程序集版本不匹配，打包会停止。解压 ZIP 后运行 `Setup.cmd --check` 检查组件，再试启动主程序。确认 ZIP 内的 EXE 和独立 EXE 校验值相同。不要将 `dist` 添加到源码仓库。

## 3. 发布到 GitHub

1. 提交并推送已测试的源码，确认 GitHub 上的目标提交与本地一致。
2. 打开 [新建 Release](https://github.com/yangzhi-dl/Shiying/releases/new)，为目标提交创建对应标签。若标签已存在，先确认它指向目标提交。不要移动已发布的标签。
3. 填写版本标题、变更和已知限制。上传同一版本目录里的三个文件。

| 附件 | 内容 |
| --- | --- |
| `Shiying.exe` | Windows 主程序 |
| `Shiying-Windows-x64.zip` | 主程序、Setup.cmd、使用说明和 MIT 许可证 |
| `SHA256SUMS.txt` | 上述两个文件的 SHA-256 |

4. 只将正式稳定版标为 Latest。发布后将 README 和更新日志中的待发布条目改为对应的版本链接，从固定版本和最新版入口下载并核对校验清单。若已发布的内容有误，请递增修订号并发布新版本。
