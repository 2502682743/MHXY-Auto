using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Liang.NotificationLib
{
    public class NotificationWindow
    {
        private static DialogResult _dialogResult = DialogResult.None;
        private static bool _isDialogShown = false;
        private static Window _modalWindow;
        private static System.Windows.Threading.DispatcherFrame _frame;

        /// <summary>
        /// 显示模态对话框
        /// </summary>
        public static DialogResult ShowModal(string message, string type = "info", string title = "提示", DialogButton buttons = DialogButton.OK)
        {
            if (Application.Current.Dispatcher.CheckAccess())
            {
                return InternalShowModal(message, type, title, buttons);
            }

            return Application.Current.Dispatcher.Invoke(() =>
            {
                return InternalShowModal(message, type, title, buttons);
            });
        }

        private static DialogResult InternalShowModal(string message, string type, string title, DialogButton buttons)
        {
            _dialogResult = DialogResult.None;

            // 创建模态窗口
            _modalWindow = new Window
            {
                Title = title,
                Width = 400,
                Height = 250,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.SingleBorderWindow,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Owner = Application.Current.MainWindow,
                Topmost = true
            };

            // 创建主容器
            var mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 内容区域
            var contentBorder = new Border
            {
                Background = GetBackgroundBrush(type),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(20),
                Padding = new Thickness(20)
            };
            Grid.SetRow(contentBorder, 0);

            var contentGrid = new Grid();
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // 图标
            var icon = new TextBlock
            {
                Text = GetIconText(type),
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 32,
                Foreground = GetForegroundBrush(type),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 5, 15, 0)
            };
            Grid.SetColumn(icon, 0);

            // 消息文本
            var textBlock = new TextBlock
            {
                Text = message,
                Foreground = GetForegroundBrush(type),
                VerticalAlignment = VerticalAlignment.Top,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14,
                Margin = new Thickness(0, 5, 0, 0)
            };
            Grid.SetColumn(textBlock, 1);

            contentGrid.Children.Add(icon);
            contentGrid.Children.Add(textBlock);
            contentBorder.Child = contentGrid;

            // 按钮区域
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 20, 20)
            };
            Grid.SetRow(buttonPanel, 1);

            // 根据按钮配置创建按钮
            var buttonConfigs = GetButtonConfigs(buttons);
            foreach (var config in buttonConfigs)
            {
                var button = new Button
                {
                    Content = config.Text,
                    Tag = config.Result,
                    MinWidth = 80,
                    Margin = new Thickness(5, 0, 0, 0),
                    IsDefault = config.IsDefault,
                    IsCancel = config.IsCancel
                };

                button.Click += (s, e) =>
                {
                    _dialogResult = (DialogResult)((Button)s).Tag;
                    _modalWindow.Close();
                };

                buttonPanel.Children.Add(button);
            }

            mainGrid.Children.Add(contentBorder);
            mainGrid.Children.Add(buttonPanel);
            _modalWindow.Content = mainGrid;

            // 窗口关闭事件
            _modalWindow.Closed += (s, e) =>
            {
                _isDialogShown = false;
            };

            // 显示模态对话框
            _isDialogShown = true;
            _modalWindow.ShowDialog();

            return _dialogResult;
        }

        private static List<ButtonConfig> GetButtonConfigs(DialogButton buttons)
        {
            return buttons switch
            {
                DialogButton.OK => new List<ButtonConfig>
            {
                new ButtonConfig { Text = "确定", Result = DialogResult.OK, IsDefault = true }
            },
                DialogButton.OKCancel => new List<ButtonConfig>
            {
                new ButtonConfig { Text = "确定", Result = DialogResult.OK, IsDefault = true },
                new ButtonConfig { Text = "取消", Result = DialogResult.Cancel, IsCancel = true }
            },
                DialogButton.YesNo => new List<ButtonConfig>
            {
                new ButtonConfig { Text = "是", Result = DialogResult.Yes, IsDefault = true },
                new ButtonConfig { Text = "否", Result = DialogResult.No }
            },
                DialogButton.YesNoCancel => new List<ButtonConfig>
            {
                new ButtonConfig { Text = "是", Result = DialogResult.Yes, IsDefault = true },
                new ButtonConfig { Text = "否", Result = DialogResult.No },
                new ButtonConfig { Text = "取消", Result = DialogResult.Cancel, IsCancel = true }
            },
                _ => new List<ButtonConfig>
            {
                new ButtonConfig { Text = "确定", Result = DialogResult.OK, IsDefault = true }
            }
            };
        }

        private static Brush GetBackgroundBrush(string type) => type switch
        {
            "success" => new SolidColorBrush(Color.FromArgb(255, 237, 247, 237)),
            "warning" => new SolidColorBrush(Color.FromArgb(255, 255, 244, 229)),
            "error" => new SolidColorBrush(Color.FromArgb(255, 253, 237, 237)),
            _ => new SolidColorBrush(Color.FromArgb(255, 229, 246, 253)) // info
        };

        private static Brush GetForegroundBrush(string type) => type switch
        {
            "success" => Brushes.Green,
            "warning" => Brushes.DarkOrange,
            "error" => Brushes.DarkRed,
            _ => Brushes.DodgerBlue
        };

        private static string GetIconText(string type) => type switch
        {
            "success" => "\uE73E",   // ✓
            "warning" => "\uE7BA",   // ⚠
            "error" => "\uE783",     // ✕
            _ => "\uE946"            // ℹ
        };

        private class ButtonConfig
        {
            public string Text { get; set; }
            public DialogResult Result { get; set; }
            public bool IsDefault { get; set; }
            public bool IsCancel { get; set; }
        }
    }

}
