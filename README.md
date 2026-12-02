# LanFileTransfer · 局域网快传

[![build](../../actions/workflows/build.yml/badge.svg)](../../actions/workflows/build.yml)
[![license](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-Framework%204.8-512BD4.svg)](https://dotnet.microsoft.com/)
[![platform](https://img.shields.io/badge/platform-Windows%207%2B-0078D4.svg)](#系统要求)

<p align="center">
  <img src="docs/screenshot.png" alt="LanFileTransfer 主界面" width="760">
</p>

**同一个局域网里，把文件从一台 Windows 甩到另一台。** 不登录、不上云、不装客户端依赖——双击 exe，接收端一开，发送端填个 IP 就发。

用于「两台电脑连着同一个路由器 / 同一个热点 / 一根网线直连」的场景：宿舍互传电影、办公室给同事发安装包、笔记本和台式机对拷、虚拟机与宿主机之间搬运。

---

## 为什么还要再造一个

- **不走公网**：文件在两台机器之间点对点直传，不经过任何服务器，也不受网盘限速、登录、会员、分享链接有效期的影响。
- **零配置**：没有服务端要装、没有账号要注册、没有二维码要扫。接收端点一下「开始接收」，发送端填 IP。
- **够小**：主程序 82 KB，加上界面库一个 DLL，总共不到 4 MB，拷到 U 盘就能带走。
- **协议简单到可以手写客户端**：4 字节魔数 + 长度前缀 + 原件字节流，任何语言三十行代码就能发文件（见[协议文档](docs/PROTOCOL.md)）。

## 功能

| 能力 | 说明 |
|---|---|
| 双向 | 每台机器既能当接收端也能当发送端 |
| 多文件排队 | 一次选中多个文件，按顺序逐个传输 |
| 拖放 | 把文件直接拖进窗口即发送（只接受文件，忽略文件夹） |
| 实时进度 | 进度条 + 瞬时速率 + 累计耗时，1 MB 缓冲块，长文件不卡界面 |
| 断点安全 | 先写 `xxx.part`，收完才改名为正式文件；中途断开不留半截垃圾 |
| 重名不覆盖 | 目标目录已有同名文件时自动变成 `报告 (1).pdf` |
| 路径安全 | 对端传来的文件名一律净化，`..\..\Windows\System32\` 这类名字会被压平成单个文件名 |
| 智能选 IP | 自动列出本机 IPv4，虚拟网卡/回环排在后面，`10.x` 私网排在前面 |
| 深色无边框 UI | 自绘标题栏，可拖动、可最小化，系统缩放 125% / 150% 下文字不糊 |

## 快速开始

### 用现成的

1. 到 [Releases](../../releases) 下载 `LanFileTransfer-win-x64.zip`，解压。
2. 需要 [.NET Framework 4.8 运行时](https://dotnet.microsoft.com/download/dotnet-framework/net48)（Windows 10 2004 及以上、Windows 11 已内置）。

### 从源码构建

```powershell
git clone <this-repo>
cd LanFileTransfer
.\build.ps1 -Test          # 还原 + 编译 + 跑 39 个单测
```

产物在 `src/LanFileTransfer.App/bin/Release/net48/`。打 zip 用 `.\build.ps1 -Package`。

也可以直接用 SDK：

```powershell
dotnet build LanFileTransfer.sln -c Release
```

## 使用

**接收端（要收文件的那台）**

1. 打开程序，窗口右上角出现绿色的 `● 正在接收 · 50505`，说明已经在监听。
2. 界面上显示的 IP 就是别人要填的地址，点「复制」可以直接拷走。
3. 文件默认落在 `桌面\LanRecv`，点「打开接收目录」直达。

**发送端（要发文件的那台）**

1. 打开程序，把接收端显示的 IP 填进输入框（端口固定 50505）。
2. 点「选择文件并发送」，或者在窗口里直接拖入文件。

传输全过程不需要在接收端做任何操作。

**只想临时改端口 / 改目录？** 目前是编译期常量，见 `Protocol.DefaultPort` 与 `MainForm.SaveDirectory`。后续会做成设置项。

## 当命令行工具用

协议是公开的，不用等 GUI。下面这段 Python 在没有装 .NET 的机器上也能把文件推进去：

```python
import socket, struct, os

def send(host, path, port=50505):
    data_size = os.path.getsize(path)
    name = os.path.basename(path).encode("utf-8")
    with socket.create_connection((host, port), timeout=15) as s:
        s.sendall(b"LFT1")
        s.sendall(struct.pack("<i", len(name)))
        s.sendall(name)
        s.sendall(struct.pack("<q", data_size))
        with open(path, "rb") as f:
            while chunk := f.read(1 << 20):
                s.sendall(chunk)
        print("peer said:", s.recv(2))   # b'OK'

send("192.168.1.20", "D:/movie.mkv")
```

完整字段定义、错误码与兼容性说明见 **[docs/PROTOCOL.md](docs/PROTOCOL.md)**。

## 项目结构

```
LanFileTransfer/
├─ src/
│  ├─ LanFileTransfer.Core/        # 协议、接收服务、发送客户端、文件名净化（netstandard2.0）
│  │   ├─ Protocol.cs
│  │   ├─ TransferServer.cs
│  │   ├─ TransferClient.cs
│  │   ├─ FileNames.cs
│  │   ├─ SpeedMeter.cs
│  │   └─ TransferEvents.cs
│  └─ LanFileTransfer.App/         # WinForms + AntdUI 界面（net48）
│      ├─ Program.cs
│      ├─ MainForm.cs              # 行为
│      ├─ MainForm.Ui.cs           # 布局
│      ├─ MainForm.Caption.cs      # 无边框标题栏
│      ├─ Theme.cs
│      └─ Resources/
├─ tests/
│  └─ LanFileTransfer.Core.Tests/  # xUnit：协议字节级一致性、净化规则、真实 socket 回环传输
├─ docs/PROTOCOL.md
├─ build.ps1
└─ .github/workflows/
```

设计上把「能跑的逻辑」全部塞进 `Core`，`App` 只负责画界面和调 `Core`。好处是协议与传输行为可以在无界面的测试里跑真实 socket（`127.0.0.1` 回环），CI 上也能验。

## 测试

```powershell
dotnet test tests/LanFileTransfer.Core.Tests/LanFileTransfer.Core.Tests.csproj
```

当前 39 个用例，覆盖：

- 头部往返编解码，以及与 `BinaryWriter` 的**逐字节一致性**（保证能和旧版本、第三方客户端互通）
- 魔数错误、文件名长度为 0 / 负数 / 超限、文件大小为负、数据流提前结束
- 路径穿越（`..\..\x`、`/etc/passwd`、`C:\Windows\x`）、非法字符、Windows 保留名（`CON`、`COM1`…）、空名回退、超长名截断
- 真实 TCP 回环：3 MB 随机数据全量比对、同名冲突落成两份、非 LFT1 拒绝连接、截断数据不落盘

## 已知限制

- 仅 Windows（WinForms + .NET Framework 4.8）。
- 不做加密，也不做身份认证：**只该在可信局域网里用**。任何人知道端口就能往里塞文件（塞进来的文件名会被净化，但内容不做校验）。
- 单文件串行发送，没有并发通道，也没有断点续传。
- 不做多播发现，IP 要手填（虚拟网卡多的时候以界面列表为准）。

## 路线图

- [ ] 端口 / 接收目录可视化设置并持久化
- [ ] UDP 广播自动发现局域网内接收端，免手填 IP
- [ ] 接收端确认弹窗（可选开启，防止陌生人投递）
- [ ] 断点续传（协议增加 offset 字段，保持向后兼容）
- [ ] 传输完成后校验 SHA-256
- [ ] 移植一份 .NET 8 单文件版本，去掉 Framework 依赖

## 参与

见 [CONTRIBUTING.md](CONTRIBUTING.md)。欢迎提 issue 说清楚「你的两台机器怎么连的 + 现象 + 界面日志那几行」，这比一句话描述有用得多。

## 许可证

[MIT](LICENSE)。第三方组件（AntdUI，Apache-2.0）见 [NOTICE](NOTICE)。

---

### English summary

A tiny point-to-point LAN file transfer tool for Windows. Receiver listens on TCP 50505; sender writes a 4-byte magic `LFT1`, a length-prefixed UTF-8 filename, an int64 payload length, then the raw bytes. The receiver answers `OK`. Writes go to a `.part` file first and are renamed on completion, incoming names are sanitized against path traversal, and collisions become `name (1).ext`. Core logic lives in a `netstandard2.0` library covered by 39 xUnit tests over real loopback sockets; the WinForms shell only draws the UI. MIT licensed.
