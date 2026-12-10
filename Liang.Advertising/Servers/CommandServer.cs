using Liang.Advertising.Data;
using Liang.Model;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 控制命令相关服务
    /// </summary>
    public static class CommandServer
    {
        /// <summary>
        /// 获取客户端的SignalR连接信息
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID或ClientId</param>
        /// <param name="connectedUsers">已连接的客户端字典</param>
        /// <returns>元组：(是否成功, 消息, 客户端对象, SignalR连接ID)</returns>
        public static (bool success, string message, Client? client, string? connectionId) GetClientConnectionInfo(
            ApplicationDbContext db,
            string clientId,
            System.Collections.Concurrent.ConcurrentDictionary<string, string> connectedUsers)
        {
            var client = db.Clients.FirstOrDefault(c => c.ClientId == clientId || c.Id.ToString() == clientId);
            if (client == null)
            {
                return (false, $"客户端 {clientId} 不存在", null, null);
            }

            if (!client.IsActive)
            {
                return (false, $"客户端 {client.ClientName} 不在线", client, null);
            }

            var connectionId = connectedUsers.FirstOrDefault(u => u.Value == client.ClientId).Key;
            if (string.IsNullOrEmpty(connectionId))
            {
                return (false, $"客户端 {client.ClientName} 未连接", client, null);
            }

            return (true, $"客户端 {client.ClientName} 已连接", client, connectionId);
        }
    }
}
