# MHXY-Auto

**梦幻西游手游电脑版自动化，适用于梦幻时空多开自动化集群 · 一控 5，拥有手机端，可实时查看任务进度与状态并操控**

一台主控端驱动多台 Windows 客户端。YOLO + PaddleOCR 读取游戏画面与文字，消息级输入注入完成点击、拖拽与键入，全局鼠标钩子把一次操作同步到所有窗口，SignalR 实时下发任务、回流刷怪进度与角色状态。全程不抢占鼠标键盘。

A single controller orchestrates many Windows workers: YOLO + PaddleOCR read the screen, message-level input injection performs clicks and drags, a global mouse hook mirrors one operation across every window, and SignalR keeps tasks, progress and character stats in sync — without stealing your mouse.

---

## 特性

- **多开群控** — 一控多，任务队列批量下发，在线状态与角色属性实时回流
- **鼠标同步器** — 操作一个窗口，其余窗口同位置同步执行：点击、拖拽、滚轮、侧键全覆盖
- **视觉识别** — YOLO 目标检测 + PaddleOCR 文字识别，CPU / GPU 双路可切，两级识别提精度
- **后台输入** — PostMessage 注入点击 / 拖拽 / 滚轮，不抢鼠标，可与人工操作并行
- **任务编排** — 师门、捉鬼、宝图、三界奇缘等，任务以插件式扩展
- **系统设置** — 图形化设置面板，识别、任务、通知、AI、账号全覆盖，配置自动持久化
- **活跃守护** — 全角色活跃值达标自动收工（关机可选）
- **断线自愈** — SignalR 无限重连 + 群组自动重入，服务端重启不掉线
- **移动端主控** — uni-app 手机端随时查看进度、下发任务

## 鼠标同步器

一个窗口里的操作，按相对位置原样复现到所有已同步窗口 —— 适合需要每个角色做同一件事的场景（统一走位、同步开背包、批量领奖）。

实现是「捕获 → 折算 → 转发」三步：

1. `WH_MOUSE_LL` 全局低级钩子捕获真实鼠标事件：左 / 右 / 中 / 侧键、双击、移动、垂直与水平滚轮
2. 判断落点属于哪个已同步窗口，换算成**相对该窗口的坐标偏移**
3. 用 `PostMessage` 把同样的动作按相同偏移投递到其余每个窗口

细节：

- 主窗口（同步触发源）覆盖一层绿色半透明遮罩，一眼看出当前同步源
- 遮罩用 `WS_EX_TRANSPARENT` 强制穿透，并在窗口位置变化时重新加固，不影响正常点击
- 拖拽全程同步：按下记录偏移 → 移动逐帧转发 → 抬起成对补发
- 触发窗口本身不重复投递，真实事件已经作用其上
- 仅在程序停止（空闲）时启用，运行中开启会被自动关闭

## 系统设置

执行端内置设置面板（「设置」按钮展开），配置写入 `SysParam` 并持久化：

| 分类 | 配置项 |
|---|---|
| 识别与点击 | GPU 识别、后台点击（PostMessage 灰度）、完成检测复核活跃值 |
| 任务开关 | 帮派分红、高级押镖、轻享服、三副本2 完全、自动修理 |
| 无人值守 | 满活跃自动关机、随机等待 5–10 分钟 |
| 运行与同步 | 一个账号登录、SVN 自启、双开路径、区服 |
| 通知 | 发件邮箱、邮箱授权码、收件邮箱 |
| AI | DeepSeek API Key、DeepSeek Base URL |
| 账号管理 | 账号密码列表，增删后「关闭并保存」生效 |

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
        ├─ PostMessage        做操作
        └─ GlobalMouseHook    同步操作
```

| 目录 | 说明 |
|---|---|
| `Liang.Advertising` | 服务端：Web API、SignalR Hub、EF Core 数据访问 |
| `Liang.Model/Liang.MHSY` | 执行端 `sysGW`：WPF 客户端，识图 + 输入注入 + 任务调度 + 鼠标同步 |
| `Liang.Model/Liang.HMConApp` | 主控端：uni-app + Vue 3 移动端界面 |
| `Liang.Model/Liang.MasterControl` | 桌面主控（WPF） |
| `Liang.Common.Win` | 公共库：鼠标消息注入、窗口激活、全局鼠标钩子、SignalR 客户端封装 |
| `Liang.Common` / `Liang.Controller` / `Liang.IAbstraction` | 服务端公共库与任务控制抽象 |
| `YOLO` | YOLO 推理封装（ONNX Runtime） |
| `Liang.Model/*` | 模型层、配置、OCR 封装、登录、通知等子模块 |

目录层级不要调整：项目间使用 `..\..\` 相对路径互相引用，扁平化会导致编译失败。

## 快速开始

### 前置准备

1. **MySQL** 实例，启动前改 `Liang.Advertising/appsettings.json` 里的 `DefaultConnection`
2. **PaddleOCR 模型** — 从 [PaddleOCR 官方](https://github.com/PaddlePaddle/PaddleOCR) 下载 `ch_PP-OCRv4_det_infer`、`ch_PP-OCRv4_rec_infer`、`ch_ppocr_mobile_v2.0_cls_infer`，放到
   `Liang.Model/Liang.MHSY/PaddleOCRLib/inference/` 下（同名目录）
3. **YOLO 模型** — 使用自己的游戏截图训练，导出 `best.onnx` 放到
   `Liang.Model/Liang.MHSY/ONNX/best.onnx`（模型与训练数据不随仓库分发）

### 运行

```bash
# 服务端
cd Liang.Advertising
dotnet run

# 执行端
cd Liang.Model/Liang.MHSY
dotnet build sysGW.csproj
# 运行输出目录下的 sysGW.exe，配置服务端地址与模型路径

# 主控端
cd Liang.Model/Liang.HMConApp
npm install && npm run dev
```

主控端云打包需在 `manifest.json` 里把 `appid` 换成自己的 DCloud 应用 ID。

## 技术栈

.NET 8 · ASP.NET Core · SignalR · EF Core (Pomelo.MySql) · WPF · ONNX Runtime (DirectML) · OpenCvSharp4 · PaddleOCRSharp · uni-app + Vue 3

## 第三方组件

`PaddleOCR.dll` 为 PaddleOCR 官方 native 库（Apache-2.0）。其余依赖见各 `*.csproj` 中的 NuGet 引用。

## 免责声明

本项目仅用于自动化与计算机视觉技术的学习与研究，与游戏官方无任何关联。请自行确认使用行为符合游戏用户协议及所在地法律法规，作者不对使用后果负责。项目不分发任何游戏美术资源、模型或客户端文件。

This project is intended solely for study and research in automation and computer vision. It is not affiliated with the game's official operators. You are responsible for ensuring your use complies with the game's terms of service and applicable laws. No game assets, models or client files are distributed here.
