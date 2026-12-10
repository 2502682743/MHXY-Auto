using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 鉴权服务：密码加盐哈希、签名令牌签发与校验、请求身份解析。
    /// 令牌为自带签名格式（v1.包体.签名），使用 HMAC-SHA256，
    /// 不依赖任何额外的 NuGet 包，便于离线环境部署。
    /// </summary>
    public static class AuthServer
    {
        /// <summary>认证方案名称</summary>
        public const string 方案名 = "Token";

        /// <summary>PBKDF2 迭代次数</summary>
        private const int 迭代次数 = 100000;

        /// <summary>盐长度（字节）</summary>
        private const int 盐长度 = 16;

        /// <summary>哈希长度（字节）</summary>
        private const int 哈希长度 = 32;

        /// <summary>加盐哈希格式前缀</summary>
        private const string 哈希前缀 = "pbkdf2";

        /// <summary>令牌有效期（小时）</summary>
        public const int 默认有效期小时 = 12;

        private static readonly object _密钥锁 = new();
        private static string? _运行时密钥;

        #region 密码哈希

        /// <summary>
        /// 判断存储的密码是否为加盐哈希格式
        /// </summary>
        public static bool 是加盐哈希(string? 存储)
        {
            return !string.IsNullOrEmpty(存储) && 存储.StartsWith(哈希前缀 + "$", StringComparison.Ordinal);
        }

        /// <summary>
        /// 生成密码加盐哈希（PBKDF2-SHA256）
        /// </summary>
        /// <param name="输入">客户端提交的密码（当前前端提交的是密码摘要，此处不区分）</param>
        public static string 创建哈希(string 输入)
        {
            if (string.IsNullOrEmpty(输入))
                return string.Empty;

            byte[] 盐 = RandomNumberGenerator.GetBytes(盐长度);
            byte[] 哈希 = Rfc2898DeriveBytes.Pbkdf2(输入, 盐, 迭代次数, HashAlgorithmName.SHA256, 哈希长度);
            return $"{哈希前缀}${迭代次数}${Convert.ToBase64String(盐)}${Convert.ToBase64String(哈希)}";
        }

        /// <summary>
        /// 校验密码。
        /// 兼容历史数据：早期数据库直接保存密码摘要（32 位十六进制），
        /// 这类记录按原样比对，登录成功后再由调用方升级为加盐哈希。
        /// </summary>
        public static bool 校验密码(string 输入, string? 存储)
        {
            if (string.IsNullOrEmpty(输入) || string.IsNullOrEmpty(存储))
                return false;

            if (!是加盐哈希(存储))
                return string.Equals(存储, 输入, StringComparison.Ordinal);

            string[] 段 = 存储!.Split('$');
            if (段.Length != 4)
                return false;

            if (!int.TryParse(段[1], out int 次数) || 次数 <= 0)
                return false;

            byte[] 盐;
            byte[] 期望;
            try
            {
                盐 = Convert.FromBase64String(段[2]);
                期望 = Convert.FromBase64String(段[3]);
            }
            catch
            {
                return false;
            }

            byte[] 实际 = Rfc2898DeriveBytes.Pbkdf2(输入, 盐, 次数, HashAlgorithmName.SHA256, 期望.Length);
            return CryptographicOperations.FixedTimeEquals(实际, 期望);
        }

        #endregion

        #region 令牌

        private sealed class 令牌包体
        {
            public int uid { get; set; }
            public string eml { get; set; } = string.Empty;
            public long exp { get; set; }
            public long iat { get; set; }
        }

        /// <summary>
        /// 获取签名密钥。配置缺失时于内存中随机生成（仅本次进程有效），并打印警告。
        /// </summary>
        public static string 获取签名密钥(IConfiguration 配置)
        {
            string? 配置值 = 配置["Auth:SigningKey"];
            if (!string.IsNullOrWhiteSpace(配置值) && 配置值.Length >= 32)
                return 配置值;

            lock (_密钥锁)
            {
                if (_运行时密钥 != null)
                    return _运行时密钥;

                _运行时密钥 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
                Console.WriteLine("[鉴权] 警告：未配置 Auth:SigningKey（至少 32 字符），已临时生成密钥。");
                Console.WriteLine("[鉴权] 警告：服务重启后已签发的令牌将全部失效，请在 appsettings.json 中固定配置。");
                return _运行时密钥;
            }
        }

        /// <summary>
        /// 签发访问令牌
        /// </summary>
        public static string 签发令牌(int userId, string email, string 密钥, int 有效小时 = 默认有效期小时)
        {
            long 现在 = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var 包体 = new 令牌包体
            {
                uid = userId,
                eml = email,
                iat = 现在,
                exp = 现在 + 有效小时 * 3600L
            };

            string 包体段 = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(包体));
            string 内容 = "v1." + 包体段;
            string 签名 = Base64UrlEncode(HmacSha256(内容, 密钥));
            return 内容 + "." + 签名;
        }

        /// <summary>
        /// 校验访问令牌
        /// </summary>
        public static bool 校验令牌(string? 令牌, string 密钥, out int userId, out string email, out long 过期时间戳)
        {
            userId = 0;
            email = string.Empty;
            过期时间戳 = 0;

            if (string.IsNullOrWhiteSpace(令牌))
                return false;

            string[] 段 = 令牌!.Split('.');
            if (段.Length != 3 || 段[0] != "v1")
                return false;

            string 内容 = 段[0] + "." + 段[1];
            byte[] 期望签名 = HmacSha256(内容, 密钥);

            byte[] 实际签名;
            try
            {
                实际签名 = Base64UrlDecode(段[2]);
            }
            catch
            {
                return false;
            }

            if (实际签名.Length != 期望签名.Length || !CryptographicOperations.FixedTimeEquals(实际签名, 期望签名))
                return false;

            令牌包体? 包体;
            try
            {
                包体 = JsonSerializer.Deserialize<令牌包体>(Base64UrlDecode(段[1]));
            }
            catch
            {
                return false;
            }

            if (包体 == null || 包体.uid <= 0 || string.IsNullOrEmpty(包体.eml))
                return false;

            if (包体.exp <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                return false;

            userId = 包体.uid;
            email = 包体.eml;
            过期时间戳 = 包体.exp;
            return true;
        }

        /// <summary>
        /// 从当前请求中取出登录用户编号（未登录返回 null）
        /// </summary>
        public static int? 取当前用户编号(ClaimsPrincipal? 用户)
        {
            string? 值 = 用户?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(值, out int id) ? id : null;
        }

        private static byte[] HmacSha256(string 内容, string 密钥)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(密钥));
            return hmac.ComputeHash(Encoding.UTF8.GetBytes(内容));
        }

        private static string Base64UrlEncode(byte[] 数据)
        {
            return Convert.ToBase64String(数据).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static byte[] Base64UrlDecode(string 文本)
        {
            string 补齐 = 文本.Replace('-', '+').Replace('_', '/');
            switch (补齐.Length % 4)
            {
                case 2: 补齐 += "=="; break;
                case 3: 补齐 += "="; break;
            }
            return Convert.FromBase64String(补齐);
        }

        #endregion
    }

    /// <summary>
    /// 令牌认证处理器。
    /// 令牌可来自 Authorization 请求头（普通 HTTP），
    /// 也可来自 access_token 查询参数（SignalR 的 WebSocket / SSE 传输无法携带请求头）。
    /// </summary>
    public class TokenAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly IConfiguration _配置;

        public TokenAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            IConfiguration 配置)
            : base(options, logger, encoder)
        {
            _配置 = 配置;
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string? 令牌 = 取令牌();
            if (string.IsNullOrWhiteSpace(令牌))
                return Task.FromResult(AuthenticateResult.NoResult());

            string 密钥 = AuthServer.获取签名密钥(_配置);
            if (!AuthServer.校验令牌(令牌, 密钥, out int userId, out string email, out _))
                return Task.FromResult(AuthenticateResult.Fail("访问令牌无效或已过期"));

            var 声明 = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Name, email)
            };

            var 身份 = new ClaimsIdentity(声明, Scheme.Name);
            var 票据 = new AuthenticationTicket(new ClaimsPrincipal(身份), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(票据));
        }

        private string? 取令牌()
        {
            string 请求头 = Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(请求头) &&
                请求头.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return 请求头.Substring(7).Trim();
            }

            // SignalR 在 WebSocket / SSE 下只能通过查询参数传令牌
            string 查询令牌 = Request.Query["access_token"].ToString();
            if (!string.IsNullOrEmpty(查询令牌))
                return 查询令牌;

            return null;
        }
    }
}
