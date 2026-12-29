# TrainerShelf · 修改器书架

Windows 上的非官方 FLiNG 修改器管理工具。用中文或英文查找游戏，选择独立版，集中管理下载、切换版本和清理文件。书架无需登录，不包含任何第三方修改器。

**[下载 Windows 版](https://github.com/CharlesYWL/TrainerShelf/releases/latest)** · [使用说明](使用说明.txt)

## 快速开始

1. 在 Releases 下载单文件 EXE，或解压完整 ZIP，运行 `TrainerShelf.exe`。支持 Windows 10 / 11，需要 .NET Framework 4.8。
2. 按 `Ctrl + F` 搜索游戏。点「查找独立版」，确认游戏版本后点「下载独立版」。旧版归档可直接选择压缩包。
3. 在「本地」启动已关联的 EXE。压缩包需手动解压，再点「导入本地 EXE」。
4. 打开「下载管理」可切换版本、复制外部文件到书架，或将选中的书架文件移到回收站。移除外部关联不会删除原件。

下载保存在 `%LOCALAPPDATA%\TrainerShelf\Downloads`，索引和关联保存在同一上级目录的 `library-v3.xml`。无法联网时仍可搜索缓存、管理和启动本地文件。

## 来源与限制

目录来自 [FLiNG 主站](https://flingtrainer.com/all-trainers/)和[历史归档](https://archive.flingtrainer.com/)。主站与归档可能重复。书架只请求公开资源，不读取其他启动器的账号或会员数据。网站可用性、版本兼容性和第三方程序的收费方式由各自提供方决定。

书架会过滤已知的自动更新安装器，下载后不会自动运行程序。文件名、版本信息及本地完整性检查不能证明文件安全。发布的书架程序未签名；请核对来源，保留系统安全防护，仅在离线单机环境使用。

## 从源码构建

在仓库根目录打开 Windows PowerShell，运行：

```powershell
.\build.cmd
```

构建使用 Windows 自带的 .NET Framework C# 编译器，输出 `TrainerShelf.exe`。无需额外 NuGet 包。运行离线检查：

```powershell
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
& $csc /nologo /codepage:65001 /r:TrainerShelf.exe /out:DownloadChecks.exe DownloadChecks.cs
.\DownloadChecks.exe
```
