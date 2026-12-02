# 参与开发

## 环境

- Windows 10/11
- .NET SDK 8（编译 + 跑测试）
- .NET Framework 4.8 目标包（`dotnet build` 时由 `Microsoft.NETFramework.ReferenceAssemblies` 自动提供，无需手装）
- 可选：Visual Studio 2022 / Rider

```powershell
dotnet restore LanFileTransfer.sln
dotnet build   LanFileTransfer.sln -c Release
dotnet test    tests/LanFileTransfer.Core.Tests/LanFileTransfer.Core.Tests.csproj
```

改完代码请保证 `dotnet build` **0 警告**、`dotnet test` 全绿再提交。

## 分工边界

| 位置 | 放什么 |
|---|---|
| `src/LanFileTransfer.Core` | 协议、socket、文件名规则、速率统计。**不引用 `System.Windows.Forms`**，必须能被 netstandard2.0 编译 |
| `src/LanFileTransfer.App` | 只做界面与事件编排，业务逻辑一律下调到 Core |
| `tests/` | 优先给 Core 加测试；涉及 socket 用 `127.0.0.1` 回环，不要连真实局域网 |

新增能力时先问一句「这个能不能在 Core 里测出来」。能测，就别写在窗口里。

## 提交

- 一个提交做一件事，写清动机（为什么改），不写「更新代码」。
- 提交信息用中文或英文均可，保持一致。
- 不要提交 `bin/`、`obj/`、`.vs/`、`LanRecv/`（已在 `.gitignore`）。
- 改协议帧格式属于**破坏性变更**：必须同时更新 `docs/PROTOCOL.md`、`Protocol.cs` 与 `ProtocolTests.cs` 的字节级断言，并在 `CHANGELOG.md` 里标 BREAKING。

## 报 Issue

请带上：

1. 两台机器的系统版本，以及它们怎么连的（同一路由器 / 热点 / 网线直连 / 虚拟机 NAT）。
2. 界面右上角状态行是否显示 `● 正在接收`。
3. 发送端窗口日志最后几行（含速率那行）。
4. 接收目录里有没有残留的 `*.part` 文件。

没有这四项的「传不过去」基本无法定位——端口不通、防火墙拦截、填错网卡 IP 的现象在界面上看起来一模一样。

## 代码风格

- 文件作用域命名空间，4 空格缩进（`.editorconfig` 已配）。
- `Core` 全部 `Nullable enable`，对外 API 带 XML 注释。
- 界面文案中文，代码标识符英文。
- 注释只解释「为什么」，不复述「做了什么」。
