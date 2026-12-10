using Liang.Advertising.Data;
using Liang.Model;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 用户相关服务
    /// </summary>
    public static class UserServer
    {
        /// <summary>
        /// 用户登录验证
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="email">用户邮箱</param>
        /// <param name="password">用户密码</param>
        /// <returns>元组：(是否成功, 消息, 用户对象)</returns>
        public static (bool success, string message, User? user) Login(ApplicationDbContext db, string email, string password)
        {
            if (string.IsNullOrEmpty(email))
            {
                return (false, "Email is required", null);
            }

            if (string.IsNullOrEmpty(password))
            {
                return (false, "Password is required", null);
            }

            var user = db.Users.FirstOrDefault(u => u.Email == email);
            if (user == null)
            {
                return (false, "User not found", null);
            }

            if (!AuthServer.校验密码(password, user.Password))
            {
                return (false, "Invalid password", null);
            }

            return (true, "Login successful", user);
        }

        /// <summary>
        /// 创建用户
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="user">用户对象</param>
        /// <returns>元组：(是否成功, 消息, 创建的用户)</returns>
        public static (bool success, string message, User? user) CreateUser(ApplicationDbContext db, User user)
        {
            if (string.IsNullOrWhiteSpace(user.Email))
            {
                return (false, "Email is required", null);
            }

            if (db.Users.Any(u => u.Email == user.Email))
            {
                return (false, "Email already exists", null);
            }

            if (string.IsNullOrEmpty(user.Password))
            {
                return (false, "Password is required", null);
            }

            // 密码统一以加盐哈希入库，不再保存可直接比对的摘要
            user.Password = AuthServer.创建哈希(user.Password);

            user.CreatedAt = DateTime.Now;
            user.UpdatedAt = DateTime.Now;
            db.Users.Add(user);
            db.SaveChanges();
            return (true, "User created successfully", user);
        }

        /// <summary>
        /// 获取用户列表
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="email">可选的邮箱过滤</param>
        /// <returns>用户列表</returns>
        public static List<User> GetUsers(ApplicationDbContext db, string email = null)
        {
            if (!string.IsNullOrEmpty(email))
            {
                return db.Users.Where(u => u.Email.Contains(email)).ToList();
            }
            return db.Users.ToList();
        }
    }
}
