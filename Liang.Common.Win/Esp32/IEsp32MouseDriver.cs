using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Liang.Common.Win.Esp32;

/// <summary>轨迹中的一步相对位移，dx/dy 范围 -127..127；DtMs 为该步等待毫秒（0 表示沿用整条轨迹的统一间隔）。</summary>
public readonly record struct Esp32Step(int Dx, int Dy, int DtMs = 0);

/// <summary>
/// ESP32 BLE HID 鼠标驱动抽象；由执行端注入实现，避免公共库直接依赖 WinRT。
/// </summary>
public interface IEsp32MouseDriver
{
    /// <summary>首次使用时查找并启用唯一已配对目标；已启用时直接返回 true。</summary>
    Task<bool> EnsureEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>发送相对位移，dx/dy 范围 -127..127。</summary>
    Task<bool> MoveAsync(int dx, int dy, CancellationToken cancellationToken = default);

    /// <summary>批量播放相对位移轨迹，固件按 intervalMs 逐点发送并等待播放完成。</summary>
    Task<bool> PlayTrajectoryAsync(IReadOnlyList<Esp32Step> steps, int intervalMs, CancellationToken cancellationToken = default);

    /// <summary>按下或释放指定按键：1=左键，2=右键，4=中键。</summary>
    Task<bool> SetButtonAsync(int button, bool down, CancellationToken cancellationToken = default);

    /// <summary>发送滚轮增量，范围 -127..127。</summary>
    Task<bool> WheelAsync(int delta, CancellationToken cancellationToken = default);

    /// <summary>关闭主机控制并中性释放按键。</summary>
    Task DisableAsync();

    /// <summary>最近一次失败原因，供日志记录。</summary>
    string LastError { get; }
}

/// <summary>
/// ESP32 硬件鼠标高层操作（点击 / 拖拽 / 滚轮，含轨迹规划）；由执行端注入实现。
/// </summary>
public interface IEsp32MouseMover
{
    /// <summary>移动到 (x,y) 后按 type 点击：0 单击，1 按下，2 抬起；canClick=false 仅定位。</summary>
    void Click(int x, int y, int sleepTime, int type, bool canClick);

    /// <summary>沿路径按住左键拖拽，delay 返回每步之间的等待毫秒。</summary>
    void Slide(IReadOnlyList<System.Drawing.Point> path, Func<int> delay);

    /// <summary>滚轮滚动 count 格，isUp=false 向下。</summary>
    void Wheel(bool isUp, int count);
}

public static class Esp32MouseDriverProvider
{
    public static IEsp32MouseDriver? Driver { get; set; }

    public static IEsp32MouseMover? Mover { get; set; }

    /// <summary>ESP32 硬件键盘；固件 0.3.5 起支持，未注入时为 null。</summary>
    public static IEsp32KeyboardDriver? Keyboard { get; set; }
}

/// <summary>
/// ESP32 BLE HID 键盘抽象；由执行端注入实现，输入经硬件设备上报给系统。
/// </summary>
public interface IEsp32KeyboardDriver
{
    /// <summary>按下或抬起一个按键；modifier 为修饰键位掩码（bit0 左 Ctrl、bit1 左 Shift、bit2 左 Alt、bit3 左 Win，bit4~7 对应右侧），usage 为 HID 键码（0~101，0 表示只改修饰键）。</summary>
    Task<bool> KeyAsync(byte modifier, byte usage, bool down, CancellationToken cancellationToken = default);

    /// <summary>点按一次按键或组合键（按下后立即抬起），如 PressAsync(0x01, 0x06) 为 Ctrl+C。</summary>
    Task<bool> PressAsync(byte modifier, byte usage, CancellationToken cancellationToken = default);

    /// <summary>输入一段可打印 ASCII 文本（大小写字母、数字、符号、空格、回车、Tab、退格），自动处理大小写与 Shift。</summary>
    Task<bool> TypeTextAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>松开全部已按下的按键。</summary>
    Task<bool> ReleaseAllAsync(CancellationToken cancellationToken = default);
}
