using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.NotificationLib
{
    public interface INotificationService
    {
        /// <summary>
        /// 显示模态信息对话框
        /// </summary>
        /// <param name="message">消息内容</param>
        /// <param name="title">对话框标题</param>
        /// <returns>用户点击确认返回true，取消/关闭返回false</returns>
        bool ShowInfoDialog(string message, string title = "提示");

        /// <summary>
        /// 显示模态确认对话框
        /// </summary>
        /// <param name="message">消息内容</param>
        /// <param name="title">对话框标题</param>
        /// <returns>用户点击确认返回true，取消返回false</returns>
        bool ShowConfirmDialog(string message, string title = "确认");

        /// <summary>
        /// 显示模态警告对话框
        /// </summary>
        /// <param name="message">消息内容</param>
        /// <param name="title">对话框标题</param>
        /// <returns>用户点击确认返回true，取消/关闭返回false</returns>
        bool ShowWarningDialog(string message, string title = "警告");

        /// <summary>
        /// 显示模态错误对话框
        /// </summary>
        /// <param name="message">消息内容</param>
        /// <param name="title">对话框标题</param>
        /// <returns>用户点击确认返回true，取消/关闭返回false</returns>
        bool ShowErrorDialog(string message, string title = "错误");

        /// <summary>
        /// 显示自定义模态对话框
        /// </summary>
        /// <param name="message">消息内容</param>
        /// <param name="title">对话框标题</param>
        /// <param name="buttons">按钮配置</param>
        /// <returns>用户点击的按钮结果</returns>
        DialogResult ShowCustomDialog(string message, string title, DialogButton buttons);
    }

    /// <summary>
    /// 对话框结果
    /// </summary>
    public enum DialogResult
    {
        None = 0,
        OK = 1,
        Cancel = 2,
        Yes = 6,
        No = 7
    }

    /// <summary>
    /// 对话框按钮配置
    /// </summary>
    public enum DialogButton
    {
        OK = 0,
        OKCancel = 1,
        YesNo = 4,
        YesNoCancel = 3
    }
}
