using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace Liang.NotificationLib
{
    public class NotificationService : INotificationService
    {
        public bool ShowInfoDialog(string message, string title = "提示")
        {
            var result = NotificationWindow.ShowModal(message, "info", title, DialogButton.OK);
            return result == DialogResult.OK;
        }

        public bool ShowConfirmDialog(string message, string title = "确认")
        {
            var result = NotificationWindow.ShowModal(message, "info", title, DialogButton.OKCancel);
            return result == DialogResult.OK;
        }

        public bool ShowWarningDialog(string message, string title = "警告")
        {
            var result = NotificationWindow.ShowModal(message, "warning", title, DialogButton.OKCancel);
            return result == DialogResult.OK;
        }

        public bool ShowErrorDialog(string message, string title = "错误")
        {
            var result = NotificationWindow.ShowModal(message, "error", title, DialogButton.OK);
            return result == DialogResult.OK;
        }

        public DialogResult ShowCustomDialog(string message, string title, DialogButton buttons)
        {
            string type = buttons == DialogButton.YesNo || buttons == DialogButton.YesNoCancel ? "info" : "info";
            return NotificationWindow.ShowModal(message, type, title, buttons);
        }
    }
}
