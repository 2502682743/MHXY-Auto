# MHXY-Auto

**梦幻西游手游电脑版自动化，适用于梦幻时空多开自动化集群 · 一控 5，拥有手机端，可实时查看任务进度与状态并操控**

![运行中的多开界面](screenshots/running.png)

一台主控端驱动多台 Windows 客户端。YOLO + PaddleOCR 读取游戏画面与文字，消息级输入注入完成点击、拖拽与键入，全局鼠标钩子把一次操作同步到所有窗口，SignalR 实时下发任务、回流刷怪进度与角色状态。全程不抢占鼠标键盘。

A single controller orchestrates many Windows workers: YOLO + PaddleOCR read the screen, message-level input injection performs clicks and drags, a global mouse hook mirrors one operation across every window, and SignalR keeps tasks, progress and character stats in sync — without stealing your mouse.

## 获取五开版本与使用咨询

关注抖音博主获取五开版本梦幻时空，以及咨询咨询使用疑问。抖音搜索 **幻月Moon**（抖音号：`dy1hsgsd25x9p`），或扫码下图：

![抖音二维码 - 幻月Moon](douyin-qr.jpg)

---

## 特性

- **多开群控** — 一控多，任务队列批量下发，在线状态与角色属性实时回流
- **鼠标同步器** — 操作一个窗口，其余窗口同位置同步执行：点击、拖拽、滚轮、侧键全覆盖
- **视觉识别** — YOLO 目标检测 + PaddleOCR 文字识别，CPU / GPU 双路可切，两级识别提精度
- **后台输入** — PostMessage 注入点击 / 拖拽 / 滚轮，不抢鼠标，可与人工操作并行
- **任务编排** — 师门、捉鬼、宝图、三界奇缘等，任务以插件式扩展
- **本地题库** — 答题任务内置 SQLite 离线题库（`QuestionMH.db`），题目命中直接作答，答完自动回填记录，不依赖远程数据库
- **系统设置** — 图形化设置面板，识别、任务、通知、AI、账号全覆盖，配置自动持久化
- **活跃守护** — 全角色活跃值达标自动收工（关机可选）
- **断线自愈** — SignalR 无限重连 + 群组自动重入，服务端重启不掉线
- **移动端主控** — uni-app 手机端：设备看板、实时截图、远程暂停 / 关机 / 排列、任务队列编辑下发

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

执行端内置设置面板（「设置」按钮展开），配置写入 `SysParam` 并持久化。

![执行端设置面板](screenshots/settings.png)

常用开关的作用：

| 开关 | 作用 |
|---|---|
| GPU 识别 | 识图走 GPU（DirectML）推理；关闭则用 CPU |
| 高级押镖 | 运镖任务走高级镖；需副本进度达标才接，否则接普通镖 |
| 轻享服 | 按轻享服区的规则跑任务（登录、活动判定分支不同） |
| 三副本2完全 | 三副本2 任务跑到"完全"档，而非普通完成 |
| 自动修理 | 任务过程中按条件自动修理装备 |
| 满活跃自动关机 | 全部角色活跃值达标后自动关机；需同时开启"完成检测复核活跃值" |
| SVN 自启 | 程序启动时自动拉起 SVN 更新客户端 |
| 一个账号登录 | 只登录账号列表里的第一个账号 |
| 鼠标同步间隔 | 同步器把一次操作转发到其余窗口时的间隔秒数（图中为 7 秒） |
| 随机等待 5–10 分钟 | 任务之间随机等待 5–10 分钟，降低规律性 |
| 完成检测复核活跃值 | 判定任务完成时重新读一次活跃值；也是满活跃关机的前置条件 |
| 后台点击（不占用鼠标，灰度） | 用 PostMessage 注入点击，不抢真实鼠标；处于灰度阶段，失败自动回退真实点击 |

其余设置分类：

| 分类 | 配置项 |
|---|---|
| 运行与同步 | 双开路径、区服、鼠标同步间隔 |
| 通知 | 发件邮箱、邮箱授权码、收件邮箱 |
| AI | DeepSeek API Key、DeepSeek Base URL、模型服务 |
| 账号管理 | 账号密码列表，增删后「关闭并保存」生效 |

### 邮箱通知（强烈建议配置）

无人值守时，如果某个窗口卡在任务里（登录超时、捉鬼卡住、宝图打不开背包、邀请入队无响应等），程序会**自动暂停运行并给指定邮箱发告警邮件**。没配邮箱的话，设备卡住了你不会收到任何提醒，进度会一直停着——所以这一项一定要配。

触发逻辑：每个任务启动时都会挂一个超时检测；到点还没完成，就把「机器名 + 超时任务名」发到收件邮箱，同时自动点「暂停」、把原因写进日志，并交给 AI 做初步归因。除了卡顿告警，活跃值完成情况、新手试炼领奖提醒、装备需要修理也会发邮件。

添加步骤：

1. **准备发件邮箱并开启 SMTP**：用 QQ 邮箱，登录网页版 →「设置 / 账户 / POP3·IMAP·SMTP 服务」→ 开启 **IMAP/SMTP 服务**，按提示发短信验证，拿到一串**授权码**（不是邮箱登录密码）。其他邮箱需把 `Liang.Common/QQMail.cs` 里的 `client.Host` 改成对应 SMTP 主机（如 163 为 `smtp.163.com`）。
2. **打开执行端设置面板**：点主界面「设置」按钮展开。
3. **填三项通知配置**：
   - 发件邮箱 —— 第 1 步开启 SMTP 的那个 QQ 邮箱
   - 邮箱授权码 —— 第 1 步拿到的授权码
   - 收件邮箱 —— 你用来接收告警的邮箱（可与发件相同）
4. **点「关闭并保存」**：账号密码、通知这类配置都在这个按钮里统一落盘到 `SysParam.ini`，下次启动自动读取。
5. **发一封测试邮件验证**：先手动跑一次会触发超时的任务，或确认日志里出现发送记录；收不到就检查授权码是否正确、SMTP 是否已开启。

> 说明：收件邮箱同时也是 SignalR 的群组名，同一收件邮箱下的设备会被归到一组统一管控。授权码属于敏感凭据，README 与仓库中均不含真实值，请只在本地设置面板里填写。

## 移动端主控（uni-app）

手机不用装客户端，打开页面就是主控台。五个页面覆盖「看状态」和「下指令」两件事：

| 页面 | 能力 |
|---|---|
| 登录 / 注册 | 邮箱 + 密码登录，注册即建号并绑定 |
| 主控端首页 | 设备卡片列表；按「全部 / 在线 / 离线」筛选并统计在线台数；卡片显示设备名、在线状态、游戏大区、轻享服、当前任务、最后更新时间；进入页面自动刷新，也可手动刷新 |
| 设备详情 | 基本信息（大区 / 状态 / 活跃值 / 最后更新）、实时截图（从服务端拉 base64）、角色列表（头像 + 活跃值）、修改任务、删除设备（二次确认） |
| 任务队列管理 | 「可选任务」与「当前队列」双栏，支持上移 / 下移 / 插入 / 删除，点「保存并发送」即时下发到该设备 |

远程控制命令（`/api/SendCommand`）：

```
关机 · 重启 · 暂停/开始 · 显示 · 排列 · 截图 · 重新发送任务队列
```

前端为 uni-app + Vue 3 + Vite，所有接口统一封装在 `utils/api.js`；页面 `onShow` 自动拉取，配合手动刷新按钮。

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
| `Lib` | 外部引用二进制目录：包含新增的 ESP32 真实硬件输入组件与第三方 DLL |

目录层级不要调整：项目间使用 `..\..\` 相对路径互相引用，扁平化会导致编译失败。

## ESP32 真实硬件鼠标与键盘

`Lib/Liang.Esp32.Ble.dll` 为本项目新增的 ESP32 真实硬件输入功能组件：通过 ESP32 设备以 BLE HID 方式接入系统，由硬件直接上报鼠标与键盘输入。鼠标支持真实的点击、拖拽与滚轮操作，并内置拟人化轨迹规划（随机速度、随机偏移与过冲），让自动操作更接近真人手感；键盘支持输入大小写字母、数字、符号及任意组合键（如 Ctrl+C），效果与物理键盘一致。键盘能力需设备固件 0.3.5 及以上版本（刷写后需在系统蓝牙中删除设备并重新配对）。详见 [`Lib/README.md`](Lib/README.md)。

## 快速开始

### 前置准备

1. **MySQL** 实例：改 `Liang.Advertising/appsettings.json` 的 `DefaultConnection`（开源副本默认是 `127.0.0.1 / root / CHANGE_ME`，须换成自己的账号密码）。**库和数据表由服务端启动时自动创建，不需要手动执行建库 SQL。**
2. **PaddleOCR 模型** — 从 [PaddleOCR 官方](https://github.com/PaddlePaddle/PaddleOCR) 下载 `ch_PP-OCRv4_det_infer`、`ch_PP-OCRv4_rec_infer`、`ch_ppocr_mobile_v2.0_cls_infer`，放到
   `Liang.Model/Liang.MHSY/PaddleOCRLib/inference/` 下（同名目录）
3. **YOLO 模型** — 直接下载 [Release v1.1.0](https://github.com/2502682743/MHXY-Auto/releases/tag/v1.1.0) 附件里的 `best.onnx`，放到
   `Liang.Model/Liang.MHSY/ONNX/best.onnx` 即可开箱使用；如需适配自己的区服 / 分辨率，也可用自己的游戏截图重新训练后替换同名文件（模型不进 git 仓库，只随 Release 分发）

### 端口与地址（三处必须一致）

服务端、执行端、手机端默认都走 `5556`。地址写死在下面三个位置，改端口或换机器部署时要一起改：

| 端 | 修改位置 | 默认值 |
|---|---|---|
| 服务端监听 | `Liang.Advertising/Program.cs` 的 `UseUrls` | `http://0.0.0.0:5556` |
| 执行端 | `Liang.Common.Win/Services/AdvertisingServiceHelper.cs` 的 `_apiBaseUrl` / `_hubUrl` | `http://127.0.0.1:5556` |
| 手机端 | `Liang.Model/Liang.HMConApp/utils/api.js` 的 `BASE_URL` | `http://127.0.0.1:5556` |

三端不在同一台机器时，把两处 `127.0.0.1` 换成服务端的实际 IP。`Liang.Advertising/Properties/launchSettings.json` 里的 `5159` 只是模板值，用 `dotnet run --no-launch-profile` 启动可绕开它、直接监听 5556。

### 运行

```bash
# 服务端（首次启动自动建库建表，稍慢）
cd Liang.Advertising
dotnet run --no-launch-profile

# 执行端
cd Liang.Model/Liang.MHSY
dotnet build sysGW.csproj
# 运行输出目录下的 sysGW.exe，配置模型路径

# 主控端
cd Liang.Model/Liang.HMConApp
npm install && npm run dev
```

主控端云打包需在 `manifest.json` 里把 `appid` 换成自己的 DCloud 应用 ID。

### 免编译运行包（`Release/`）

仓库根目录的 `Release/` 为 Windows 执行端（`sysGW`）的免编译运行包，可直接运行其中的 `sysGW.exe`，无需自行编译；模型已随包附带（`ONNX/`、`inference/`、`Models/`）。

该目录是作者本地构建输出的副本，已剔除个人配置与密钥文件（`SysParam.ini` 及其备份、实例清单、日志、截图等）；答题题库 `QuestionMH.db` 随包附带，放在 `sysGW.exe` 同目录即自动启用。首次运行请在程序界面中配置自己的服务端地址、账号与 API Key。

### 首次使用顺序

1. 服务端跑起来、确认 MySQL 连接串正确，日志出现建库成功提示。
2. 手机端打开主控页 → 登录页点「立即注册」建号（对应服务端 `/api/CreateUser`）。
3. 执行端启动并配置模型路径；设备上线后即可在主控页看到，之后就能下任务、看截图和状态。

## 技术栈

.NET 8 · ASP.NET Core · SignalR · EF Core (Pomelo.MySql) · WPF · ONNX Runtime (DirectML) · OpenCvSharp4 · PaddleOCRSharp · uni-app + Vue 3

## 第三方组件

`PaddleOCR.dll` 为 PaddleOCR 官方 native 库（Apache-2.0）。其余依赖见各 `*.csproj` 中的 NuGet 引用。

## 免责声明

本项目仅用于自动化与计算机视觉技术的学习与研究，与游戏官方无任何关联。请自行确认使用行为符合游戏用户协议及所在地法律法规，作者不对使用后果负责。项目不分发任何游戏官方美术资源或客户端文件；Release 中附带的是作者自行训练的 YOLO 识别权重（`best.onnx`），仅用于图像检测演示，不含游戏官方素材。

This project is intended solely for study and research in automation and computer vision. It is not affiliated with the game's official operators. You are responsible for ensuring your use complies with the game's terms of service and applicable laws. No official game assets or client files are distributed; the YOLO recognition weight (`best.onnx`) attached in the Release is self-trained by the author for image-detection demonstration and contains no official game material.
