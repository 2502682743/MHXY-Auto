using Liang.Advertising.Data;
using Liang.Model;
using Microsoft.EntityFrameworkCore;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 客户端相关服务
    /// </summary>
    public static class ClientServer
    {
        /// <summary>
        /// 获取客户端列表（必须传入userId，可选传入clientId进行筛选）
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="userId">用户ID（必填）</param>
        /// <param name="clientId">客户端标识字符串（可选，用于筛选特定客户端）</param>
        /// <returns>元组：(是否成功, 消息, 客户端列表)</returns>
        public static (bool success, string message, List<Client> clients) GetClients(ApplicationDbContext db, int userId, string? clientId = null)
        {
            if (!db.Users.Any(u => u.Id == userId))
            {
                return (false, "User not found", new List<Client>());
            }

            var query = db.Clients.Where(c => c.UserId == userId);
            
            // 如果提供了clientId，则筛选特定客户端（使用ClientId字符串字段）
            if (!string.IsNullOrEmpty(clientId))
            {
                query = query.Where(c => c.ClientId == clientId);
            }
            
            var clients = query.Include(c => c.User).ToList();
            return (true, "Clients retrieved successfully", clients);
        }

        /// <summary>
        /// 创建或更新客户端
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="client">客户端对象</param>
        /// <returns>元组：(是否成功, 消息, 客户端对象, 是否为新建)</returns>
        public static (bool success, string message, Client? client, bool isCreated) CreateClient(ApplicationDbContext db, Client client)
        {
            if (!db.Users.Any(u => u.Id == client.UserId))
            {
                return (false, "User with specified UserId does not exist", null, false);
            }

            var existingClient = db.Clients.FirstOrDefault(c => c.ClientId == client.ClientId);
            if (existingClient != null)
            {
                existingClient.UserId = client.UserId;
                existingClient.ClientName = client.ClientName;
                existingClient.IsActive = client.IsActive;
                existingClient.UpdatedAt = DateTime.Now;
                db.SaveChanges();
                return (true, "Client updated successfully", existingClient, false);
            }

            client.CreatedAt = DateTime.Now;
            client.UpdatedAt = DateTime.Now;
            db.Clients.Add(client);
            db.SaveChanges();
            return (true, "Client created successfully", client, true);
        }

        /// <summary>
        /// 删除客户端及相关数据
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="userId">用户ID</param>
        /// <param name="clientId">客户端ID</param>
        /// <returns>元组：(是否成功, 消息)</returns>
        public static (bool success, string message) DeleteClient(ApplicationDbContext db, int userId, int clientId)
        {
            if (!db.Users.Any(u => u.Id == userId))
            {
                return (false, "User not found");
            }

            var client = db.Clients.FirstOrDefault(c => c.Id == clientId && c.UserId == userId);
            if (client == null)
            {
                return (false, "Client not found or not belong to current user");
            }

            TaskStatusServer.DeleteTaskStatusesByClientId(db, clientId);

            var clientStatuses = db.ClientStatuses.Where(cs => cs.ClientId == clientId).ToList();
            db.ClientStatuses.RemoveRange(clientStatuses);

            var screenshots = db.ClientScreenshots.Where(cs => cs.ClientId == clientId).ToList();
            db.ClientScreenshots.RemoveRange(screenshots);

            db.Clients.Remove(client);
            db.SaveChanges();

            return (true, "Client deleted successfully");
        }
    }
}
