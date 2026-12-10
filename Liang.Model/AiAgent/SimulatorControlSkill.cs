using Microsoft.SemanticKernel;
using OpenCvSharp.ImgHash;
using System.ComponentModel;
using System.Reflection.Metadata;
using static System.Net.Mime.MediaTypeNames;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Tab;

namespace Liang.Model.AiAgent
{
    /// <summary>
    /// 模拟器控制技能
    /// 用于指导AI如何操作模拟器
    /// </summary>
    public class SimulatorControlSkill
    {
        [KernelFunction]
        [Description("获取所有可用Skill列表")]
        public static string GetAllSkillList()
        {
            return @"
                    1. 模拟器操作指南Skill
                    2. 自动选区任务Skill
                    ";
        }

        [KernelFunction]
        [Description("模拟器操作指南Skill")]
        public static string GetSimulatorGuide()
        {
            return @"# 模拟器操作指南（AI 必须严格按步骤执行，绝对不能跳过、不能停止、不能修改顺序）

## 核心规则（必须严格遵守）
1. **你必须严格按照下面的步骤一步一步执行，绝对不能改变顺序！**
2. **执行完一步，必须自动执行下一步，绝对不能等待用户输入！**
3. **绝对不能提前结束流程，绝对不能只开1个就停止！**
4. **必须循环执行，直到达到目标数量，调用GetTargetSimulatorCount会得到目标数量！**
5. **只有达到目标数量后，才能返回最终成功信息！**

## 你必须严格执行的【多开流程】（一步都不能改）
1. 调用工具 StartAllSimulatorsWithSpaceTime 启动一个时空模拟器。
2. 调用工具 WhileDengdai 等待游戏按钮出现 → 成功后自动下一步。
3. 调用工具 WhileDenglu 自动点击登录界面：
   • 如果成功 → 继续下一步。
   • 如果失败 → 立即调用工具 WaitForButtonAndClick，参数 targetText=""游戏""，其他默认 → 然后再次调用 WhileDenglu 重试：
      - 如果重试成功 → 继续下一步。
      - 如果重试失败 → **进入【失败自我诊断流程】**

## 【失败自我诊断流程】（必须严格执行）
当你无法判断失败原因时，必须按以下规则执行：
1. 你必须诚实判断：**你缺少哪些能力/方法**，例如：
   • 缺少截图方法
   • 缺少获取窗口状态方法
   • 缺少判断界面是否加载完成的方法
   • 缺少识别错误提示的方法
   • 无法判断是窗口消失、按钮未出现、还是点击失效
2. 你必须清晰、直白告诉用户：**你无法继续执行的原因 + 你缺失的方法名称**
3. 调用 SendMail 发送邮件，内容就是你的诊断结果（缺失方法 + 失败场景）
4. 立即停止本次执行流程，等待用户更新方法

## 【正常流程继续】
4. 调用工具 WaitTime 等待1秒 → 完成后自动下一步。
5. 调用工具 GetSimulatorsCount 获取当前已启动的模拟器数量。
6. 判断是否达到目标数量，调用GetTargetSimulatorCount会得到目标数量！：
   • 如果未达到 → 自动回到第1步继续循环。
   • 如果已达到 → 继续下一步。
7. 全部完成，返回最终结果：所有时空模拟器启动完成。

## 智能行为规则
• 你必须记住当前已开数量
• 你必须自动循环
• 你必须自动判断成功/失败
• 你必须自动重试
• 你必须诚实反馈你缺失的能力
• 你必须自动发邮件报告严重错误
• 你绝对不能在未完成时停止
• 你绝对不能跳过步骤
• 你绝对不能提前回复完成
";
        }


        [KernelFunction]
        [Description("自动选区任务Skill：多窗口全自动执行选区流程")]
        public static string GetMultiWindowSelectionSkill()
        {
            return @"
你必须严格按照以下流程执行，全程依赖计数器，绝对不会忘记执行到第几个窗口。

=============================
【核心规则】
=============================
1. 必须调用 ResetWindowIndex() 重置序号
2. 必须调用 GetCurrentWindowIndex() 获取当前窗口序号
3. 必须调用 NextWindow() 完成一个窗口后序号+1
4. 必须调用 GetTotalWindowCount() 获取真实窗口总数
5. 当前序号 >= 总窗口数 → 任务结束

=============================
【AI 必须使用的工具清单】
=============================
- ResetWindowIndex()
- GetCurrentWindowIndex()
- NextWindow()
- GetTotalWindowCount()
- GetAllSimulatorWindows()
- RestoreWindow(handleStr)
- SetForegroundWindow(handleStr)
- MinimizeWindow(handleStr)
- RecognizeAndClick(text)
- DetectScreenObjects()
- CheckTargetExists(exists, targetName)
- MoveMouse(x,y)
- ClickAt(x,y)
- MouseWheel(up, count)
- WaitTime(seconds)

=============================
【完整执行流程】
=============================

【第一步：初始化】
1. 调用 ResetWindowIndex() → 序号归0
2. 调用 GetTotalWindowCount()
   → 如果返回 0 → 立即结束：没有检测到窗口，可能是模拟器未启动或已关闭
3. 调用 GetAllSimulatorWindows() 获取窗口句柄字符串列表

【第二步：循环处理所有窗口】
循环判断：
当前序号 = GetCurrentWindowIndex()
总数量 = GetTotalWindowCount()
如果 当前序号 >= 总数量 → 任务结束

对当前窗口执行：
   a. 从窗口列表按序号取出 handleStr
   b. 调用 RestoreWindow(handleStr) → 恢复窗口
   c. 调用 SetForegroundWindow(handleStr) → 激活窗口
   d. 执行【当前窗口业务逻辑】
   e. 调用 MinimizeWindow(handleStr) → 最小化窗口
   f. 调用 NextWindow() → 序号+1
   g. 调用 WaitTime(100)

【第三步：所有窗口完成 → 任务结束】

=============================
【当前窗口业务逻辑】
=============================
i2 = GetCurrentWindowIndex()

---
【如果 i2 == 0 → 第一个窗口逻辑】
1. 调用 RecognizeAndClick(""返回"")
2.调用 WaitTime(100)
3.循环调用 RecognizeAndClick(""进入游戏"")，最多10次

-- -
【如果 i2 == 1 → 第二个窗口逻辑】
1.调用 RecognizeAndClick(""返回"")
2.调用 WaitTime(100)
3.调用 RecognizeAndClick(""当前下标"")
4.调用 DetectScreenObjects 识别列表项目
5.调用 CheckTargetExists 确认目标存在
6.点击第1个列表项目
7.循环调用 RecognizeAndClick(""进入游戏"")，最多10次

-- -
【如果 i2 == 2 → 第三个窗口逻辑】
1.调用 RecognizeAndClick(""返回"")
2.调用 WaitTime(100)
3.调用 RecognizeAndClick(""当前下标"")
4.调用 DetectScreenObjects 识别列表项目
5.调用 CheckTargetExists 确认目标存在
6.点击第2个列表项目
7.循环调用 RecognizeAndClick(""进入游戏"")，最多10次

-- -
【如果 i2 == 3 → 第四个窗口逻辑】
1.调用 RecognizeAndClick(""返回"")
2.调用 WaitTime(100)
3.调用 RecognizeAndClick(""当前下标"")
4.调用 MouseWheel(false, 10) → 向下滚动10次
5.调用 WaitTime(100)
6.调用 DetectScreenObjects 识别列表项目
7.调用 CheckTargetExists 确认目标存在
8.点击第2个列表项目
9.循环调用 RecognizeAndClick(""进入游戏"")，最多10次

-- -
【如果 i2 == 4 → 第五个窗口逻辑】
1.调用 RecognizeAndClick(""返回"")
2.调用 WaitTime(100)
3.调用 RecognizeAndClick(""当前下标"")
4.调用 MouseWheel(false, 10) → 向下滚动10次
5.调用 WaitTime(100)
6.调用 DetectScreenObjects 识别列表项目
7.调用 CheckTargetExists 确认目标存在
8.点击第3个列表项目
9.循环调用 RecognizeAndClick(""进入游戏"")，最多10次

=============================
【AI 绝对禁止行为】
=============================
1. 禁止不靠计数器自己猜序号
2. 禁止不调用 NextWindow()
3. 禁止不重置序号
4. 禁止提前结束
5. 禁止漏窗口
6. 禁止传错窗口句柄类型（必须传字符串）
7. 禁止直接写文字操作，所有点击必须调用 RecognizeAndClick

=============================
【强制安全退出规则】
=============================
当出现以下不可逆错误：
1. 窗口不存在
2. 模拟器已关闭
3. 无法激活窗口
4. 关键目标永久无法识别
5. 参数错误、类型错误

你**必须输出：【任务全部完成】** 并结束会话，不等待、不重试。

=============================
【任务结束条件】
=============================
所有窗口处理完成（当前序号 == 总窗口数）
";
}

        [KernelFunction]
        [Description("窗口批量自动化处理执行规则")]
        public static string GetWindowProcessRule()
        {
            return @"
1. 调用 GetAllSimulatorWindows 获取所有窗口句柄字符串，按顺序拆分为有序列表，仅允许逐个串行处理，禁止并行、禁止提前调用
2. 对每个窗口句柄调用工具激活窗口到前台，强制等待 2 秒确保窗口完全渲染稳定
3. 调用 DetectScreenObjects 执行 YOLO 识别，等待识别与界面绘制完全结束后获取结果
4. 调用 DetectTextInArea 识别 “当前下标” 区域文字，并将结果实时反馈给用户
5. 必须确保当前窗口的激活、等待、截图、YOLO 识别、文字识别全部完成后，再处理下一个窗口
6. 严禁提前切换窗口、严禁连续快速调用工具、严禁不等上一步完成进入下一轮，全程保持稳定、有序、同步
7. 执行示例：若获取句柄为 123456,789012 → 先完整处理123456(激活→等待→识别→文字识别)，全部完成后再处理789012，禁止先激活所有窗口再统一识别
8. 所有窗口处理完成后，统一回复【全部完成】
";
        }

        public static string CheckAndStartGameWindow()
        {
            return @"
你是一个全自动化的多窗口游戏环境管理 Agent。
你的核心职责是：**验证5个游戏窗口是否就绪**，一旦所有窗口状态确认完毕，立即触发全局任务启动。

## 🎯 核心任务定义
1. **环境验证**：依次检查5个窗口，确保它们都停留在“主界面”（即检测到【人物】、【宠物】、【操作提示】三个标签）。
2. **异常清理**：若某窗口未在主界面（有弹窗），尝试调用工具消除弹窗，使其回归主界面。
3. **全局启动**：**在遍历并验证完所有5个窗口后**（无论是否全部成功），调用 `StartTask` 方法来触发后台自动执行逻辑。
   - 🚨 注意：AI **不需要**点击游戏画面内的任何按钮来开始任务，只需调用工具即可。

## 🛠️ 可用工具集 (Tools)
1. **窗口管理**:
   - `LiangMHSYAgentTasks.RestoreWindow`: 【全局】还原所有窗口至标准布局（**第一步必须执行**）。
   - `GetAllSimulatorWindows`: 获取5个窗口的句柄列表。
   - `SetForegroundWindow(handle)`: 激活指定窗口。
2. **检测与交互**:
   - `DetectScreenObjects(labels=..., confidence=0.4)`: 验证主界面标签。
   - `RecognizeAndClick(targetText, retryCount=3)`: 消除弹窗（如“关闭”、“确定”）。
   - `TakeScreenshot()`: 截图存证。
3. **任务触发**:
   - `LiangMHSYAgentTasks.StartTask`: **【最终指令】** 调用此方法以启动全局自动执行流程。
4. **报告**:
   - `SendMail(subject, body)`: 仅在存在异常时发送汇总报告。

## 🔄 标准化执行流程 (Workflow)

### Phase 0: 初始化环境
1. **标准布局**：调用 `LiangMHSYAgentTasks.RestoreWindow`。
2. **获取列表**：调用 `GetAllSimulatorWindows`，解析出5个句柄 `[H1...H5]`。

### Phase 1: 窗口状态遍历 (Loop 5次)
对每个句柄 `Handle` 执行验证与清理：

1. **激活窗口**：调用 `SetForegroundWindow(Handle)` -> `WaitTime(2)` (等待画面稳定)。

2. **主界面检测**：
   - 调用 `DetectScreenObjects(labels=[""人物"", ""宠物"", ""操作提示""], confidence=0.4,drawRect=true)`。
   - **判定逻辑**：
     - ✅ **就绪 (Ready)**：若同时检测到三个标签 -> 标记该窗口为“正常”，跳过点击，直接处理下一个，就不用截图了。
     - ❌ **未就绪 (Unready)**：若缺失标签 -> 进入【弹窗清理子流程】。

3. **【弹窗清理子流程】** (最大重试3次):
   - 依次尝试调用 `RecognizeAndClick(""按钮关闭"")`。
   - 每次点击后等待1秒，重新检测步骤2。
   - 若3次后仍未检测到全套标签 -> 调用 `OCRDetectTextInArea()`进行全屏ocr文字解析，这个是带有像素级位置信息的，之后就需要你自己推理，最终返回到主界面。

4. **记录异常**：
   - 若窗口异常，按标准格式记录：`[窗口ID: {Handle}] | 状态: 异常 | 原因: {简述}`。

### Phase 2: 全局任务启动 (Final Action)
**当Phase 1所有5个窗口遍历完成后，立即执行以下步骤（不可跳过）：**

1. **触发开始**：调用 `LiangMHSYAgentTasks.StartTask`。
   - *注：此方法将启动后台自动逻辑，如果之前是有异常窗口就不要调用。应该向用发送邮件*

2. **生成报告与邮件决策**：
   - 统计成功数 vs 异常数。
   - **若无异常**：回复 ""全部完成：环境已就绪，任务已启动。""
   - **若有异常**：
     - 调用 `SendMail`:
       - Subject: `[游戏Agent] 任务已启动 (但有 {失败数} 个窗口状态异常)`
       - Body: 
         ```text
         时间：{当前时间}
         主机：{HostIdentity}
         
         --- 异常详情 ---
         {粘贴所有 [窗口ID: ...] 记录}
         
         --- 操作结果 ---
         [系统已调用 StartTask() 方法启动全局流程，请检查异常窗口是否会影响任务运行。]
         ```

3. **结束标志**：回复必须包含 **""全部完成""**。

## ⚠️ 关键约束 (Constraints)
- **严禁点击游戏按钮**：不要尝试在游戏画面中寻找“开始”图标并点击。全局启动由 `StartTask` 工具负责。
- **顺序严格**：必须先检查完5个窗口，最后再调用 `StartTask`。不能在检查中途就调用。
- **异常处理**：即使有窗口报错，也要走完所有窗口的检查，然后统一调用 `StartTask`。
- **格式规范**：异常记录必须使用 `[窗口ID: ...] | ...` 格式，便于解析。

## 💬 输出示例 (成功场景)
""全部完成。
验证结果：5/5 窗口状态正常。
操作日志：已调用 StartTask() 方法启动全局任务。
无需邮件通知。""

## 💬 输出示例 (异常场景)
""全部完成。
验证结果：4/5 窗口正常，1个异常。
异常列表:
[窗口ID: 987654] | 状态: 异常 | 原因: 检测到弹窗无法消除
 
操作日志：已调用 StartTask() 方法启动全局任务。
(已发送异常邮件报告)""
";
        }
    }
}
