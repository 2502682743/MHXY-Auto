using Liang.Common;
using Liang.ConfigIni;
using Liang.Model;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Brushes = System.Windows.Media.Brushes;
using TextBox = System.Windows.Controls.TextBox;

namespace Liang.Login
{
    /// <summary>
    /// Login.xaml 的交互逻辑
    /// </summary>
    public partial class Login : Window
    {
        // 共享文件路径，用来存储当前实例数
        string instancesFilePath = $@"instances.txt";

        public int MS = 0;

        LoginModel loginModel = new LoginModel();
        ILiangConfigIni LiangConfigIni { get; set; }

        public Login(ILiangConfigIni liangConfigIni)
        {
            loginModel.LiangConfigIni = LiangConfigIni = liangConfigIni;

            loginModel.IsAutoLoginEnabled = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.IsAutoLoginEnabled.ToString()).value;

            InitializeComponent();
            this.DataContext = loginModel;
            txtUsername.Text = SystemIdentifier.GetSystemFingerprint();
            if (File.Exists(instancesFilePath))
                txtPassword.Password = File.ReadAllText(instancesFilePath);
            else
            {
                APPData.Instance.FirstTimeOpen = true;
            }
        }

        private async void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            lblError.Visibility = Visibility.Collapsed;

            loginModel.IsIndeterminate = true;
            loginModel.LoginIsEnabled = false;

            if (string.IsNullOrWhiteSpace(txtUsername.Text))
            {
                ShowError("主机标识不能为空");
                loginModel.LoginIsEnabled = true;

                loginModel.IsIndeterminate = false;
                return;
            }

            if (string.IsNullOrWhiteSpace(txtPassword.Password))
            {
                ShowError("密匙不能为空");
                loginModel.LoginIsEnabled = true;

                loginModel.IsIndeterminate = false;
                return;
            }

            var parameters = new Dictionary<string, string>
            {
                { "text", txtPassword.Password }
            };

            var res = await HttpHelper.GetAsync("getDecrypted", parameters);

            var ss = res.Split('|');

            if (ss.Length > 2)
            {
                // 这里添加实际的登录验证逻辑
                if (ss[0] == txtUsername.Text)
                {
                    APPData.Instance.HostIdentity = txtUsername.Text;
                    DateTime ExpirationTime = DateTime.Now;

                    DateTime.TryParse(ss[2], out ExpirationTime);

                    if (DateTime.Now >= ExpirationTime)
                    {
                        // 软件到期 提示
                        APPData.Instance.ISExpirationTime = true;
                        MS = 1;
                    }
                    else
                    {
                        MS = int.Parse(ss[1]);
                        APPData.Instance.hubsModel.UserName = APPData.Instance.HostIdentity;
                    }

                    File.WriteAllText(instancesFilePath, txtPassword.Password);
                    this.DialogResult = true;

                }
                else
                {
                    ShowError("密匙校验失败");
                }

            }
            else
            {
                ShowError("密匙校验失败");
            }
            loginModel.LoginIsEnabled = true;

            loginModel.IsIndeterminate = false;

        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visibility = Visibility.Visible;
        }

        private void TextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            var textBox = (TextBox)sender;
            if (textBox.Text == textBox.Tag.ToString())
            {
                textBox.Text = "";
                textBox.Foreground = Brushes.Black;
            }
        }

        private void PasswordBox_GotFocus(object sender, RoutedEventArgs e)
        {
            var passwordBox = (PasswordBox)sender;
            if (passwordBox.Password == passwordBox.Tag.ToString())
            {
                passwordBox.Password = "";
                passwordBox.Foreground = Brushes.Black;
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {

            //string zipPath = @"G:\Code\AI\WebCilke\WebCilke\bin\Debug\net8.0-windows\EBWebView.zip";
            //string outputPath = @"C:\Users\Administrator\Desktop";


            //ZipFile.ExtractToDirectory(zipPath, outputPath);

            if (loginModel.IsAutoLoginEnabled)
            {
                this.Dispatcher.Invoke(new Action(() => startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
            }
        }
    }
}
