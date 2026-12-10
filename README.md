# MHXY-Auto
MHXY-Auto｜梦幻西游手游电脑版自动化，适用于梦幻时空多开自动化集群 · 一控5,拥有手机端，可实时查看任务进度与状态并操控
# MHXY-Auto

一台主控端驱动多台 Windows 客户端。YOLO + PaddleOCR 读取游戏画面与文字，消息级输入注入完成点击、拖拽与键入，SignalR 实时下发任务、回流刷怪进度与角色状态。全程不抢占鼠标键盘。

A single controller orchestrates many Windows workers: YOLO + PaddleOCR read the screen, message-level input injection performs clicks and drags, and SignalR keeps tasks, progress and character stats in sync — without stealing your mouse.

---

## 特性

- **多开群控** — 一控多，任务队列批量下发，在线状态与角色属性实时回流
- **视觉识别** — YOLO 目标检测 + PaddleOCR 文字识别，CPU / GPU 双路，两级识别提精度
- **后台输入** — PostMessage 注入点击 / 拖拽 / 滚轮，不抢鼠标，可与人工操作并行
- **任务编排** — 师门、捉鬼、宝图、三界奇缘等，任务以插件式扩展
- **活跃守护** — 全角色活跃值达标自动收工（关机可选）
- **断线自愈** — SignalR 无限重连 + 群组自动重入，服务端重启不掉线

## 架构

```
  uni-app 主控端（手机）
        │  HTTP / SignalR
        ▼
  Liang.Advertising  服务端  .NET 8 · ASP.NET Core · EF Core + MySQL
        │  SignalR Hub  ↕  任务下发 / 状态回流
        ▼
  sysGW 客户端 × N   执行端  WPF .NET 8
        ├─ YOLO / PaddleOCR   看屏幕
        └─ PostMessage        做操作
```

| 目录                           | 说明                                   |
| ---------------------------- | ------------------------------------ |
| `Liang.Advertising`          | 服务端：Web API、SignalR Hub、EF Core 数据访问 |
| `Liang.Model/Liang.MHSY`     | 执行端 `sysGW`：WPF 客户端，识图 + 输入注入 + 任务调度 |
| `Liang.Model/Liang.HMConApp` | 主控端：uni-app + Vue 3 移动端界面            |
| `Liang.Common.Win`           | 公共库：鼠标消息注入、窗口激活、SignalR 客户端封装        |
| `Liang.MasterControl`        | 桌面端主控（WPF）                           |

## 快速开始

```bash
# 服务端（需 MySQL，连接串见 appsettings.json）
cd Liang.Advertising
dotnet run

# 执行端
cd Liang.Model/Liang.MHSY
dotnet build sysGW.csproj
# 输出目录下的 sysGW.exe 运行，首次启动配置服务端地址与识别模型路径

# 主控端
cd Liang.Model/Liang.HMConApp
npm install && npm run dev
```

运行前需准备：MySQL 实例、YOLO ONNX 模型、PaddleOCR 模型文件。

## 技术栈

.NET 8 · ASP.NET Core · SignalR · EF Core (Pomelo.MySql) · WPF · ONNX Runtime (DirectML) · OpenCvSharp4 · PaddleOCRSharp · uni-app + Vue 3

## 免责声明

本项目仅用于自动化与计算机视觉技术的学习与研究，与游戏官方无任何关联。请自行确认使用行为符合游戏用户协议及所在地法律法规，作者不对使用后果负责。项目不分发任何游戏美术资源、模型或客户端文件。

This project is intended solely for study and research in automation and computer vision. It is not affiliated with the game's official operators. You are responsible for ensuring your use complies with the game's terms of service and applicable laws. No game assets, models or client files are distributed here.
