using Liang.ConfigIni;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Login
{
    public class LoginController : ILogin
    {
        public bool ShowLogin(ILiangConfigIni liangConfigIni)
        {
            Login login = new Login(liangConfigIni);

            if (!login.ShowDialog().Value)
            {
                Environment.Exit(0);  // 退出程序，返回0表示正常退出
                return false;
            }
            else
            {
                return true;
            }
        }
    }
}
