# 英雄联盟与云顶之弈国际服汉化工具

Windows 上的非官方工具。启动后将已安装的英雄联盟正式服和独立 TFT 的产品语言设为大陆简体中文（`zh_CN`），并打开 Riot Client。

只安装英雄联盟或只安装独立 TFT 都可以使用。助手会处理已安装的一款；两款都安装时会同时处理。需要已安装 Riot Client，并且至少一款正式服游戏已经生成产品设置。

## 使用

1. 退出独立 TFT 或结束英雄联盟对局。
2. 下载并运行仓库中的 [LeagueChinese-TFT.exe](./LeagueChinese-TFT.exe)，再从 Riot Client 更新或启动游戏。
3. 保持助手窗口打开。按 **Q** 结束监测。

## 工作原理

程序读取本机 Riot 安装记录，每半秒检查两个正式服产品设置中的 `settings.locale`。如果语言被重置，它会重新写入 `zh_CN`。检测到英雄联盟对局或独立 TFT 进程时暂停写入，进程退出后恢复。程序还会检查新生成的英雄联盟大厅日志中的启动语言。TFT 的显示语言需在客户端内核对。游戏语言资源由 Riot 提供，客户端更新可能影响效果。

## 编译

在安装了 .NET Framework 4.x 的 64 位 Windows 上，从仓库目录运行以下 PowerShell 命令。

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Web.Extensions.dll /out:LeagueChinese-TFT.exe LeagueChinese.cs
```
