using Liang.Advertising.Data;
using Liang.Model;
using Microsoft.EntityFrameworkCore;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 客户端状态相关服务
    /// </summary>
    public static class ClientStatusServer
    {
        /// <summary>
        /// 获取客户端状态列表（必须传入userId，可选传入clientId进行筛选）
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="userId">用户ID（必填）</param>
        /// <param name="clientId">客户端标识字符串（可选，用于筛选特定客户端状态）</param>
        /// <returns>元组：(是否成功, 消息, 客户端状态列表)</returns>
        public static (bool success, string message, List<ClientStatus> clientStatuses) GetClientStatuses(ApplicationDbContext db, int userId, string? clientId = null)
        {
            if (!db.Users.Any(u => u.Id == userId))
            {
                return (false, "User not found", new List<ClientStatus>());
            }

            var query = db.ClientStatuses.Where(cs => cs.Client.UserId == userId);
            
            // 如果提供了clientId，则筛选特定客户端状态（通过Client的ClientId字符串字段）
            if (!string.IsNullOrEmpty(clientId))
            {
                query = query.Where(cs => cs.Client.ClientId == clientId);
            }
            
            var clientStatuses = query.Include(cs => cs.Client).ThenInclude(c => c.User).ToList();
            return (true, "Client statuses retrieved successfully", clientStatuses);
        }

        /// <summary>
        /// 创建或更新客户端状态
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientStatus">客户端状态对象</param>
        /// <returns>元组：(是否成功, 消息, 客户端状态对象, 是否为新建)</returns>
        public static (bool success, string message, ClientStatus? clientStatus, bool isCreated) CreateClientStatus(ApplicationDbContext db, ClientStatus clientStatus)
        {
            if (!db.Clients.Any(c => c.Id == clientStatus.ClientId))
            {
                return (false, "Client with specified ClientId does not exist", null, false);
            }

            var existingStatus = db.ClientStatuses.FirstOrDefault(cs => cs.ClientId == clientStatus.ClientId);
            if (existingStatus != null)
            {
                existingStatus.GameRegion = clientStatus.GameRegion;
                existingStatus.IsLuxuryClothing = clientStatus.IsLuxuryClothing;
                existingStatus.CurrentTask = clientStatus.CurrentTask;
                existingStatus.Status = clientStatus.Status;
                existingStatus.Screenshot = clientStatus.Screenshot;
                existingStatus.UploadedAt = DateTime.Now;
                db.SaveChanges();
                return (true, "Client status updated successfully", existingStatus, false);
            }

            clientStatus.CreatedAt = DateTime.Now;
            clientStatus.UploadedAt = DateTime.Now;
            db.ClientStatuses.Add(clientStatus);
            db.SaveChanges();
            return (true, "Client status created successfully", clientStatus, true);
        }

        /// <summary>
        /// 同时创建用户、客户端和客户端状态
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="request">创建请求对象</param>
        /// <returns>元组：(是否成功, 消息, 用户, 客户端, 客户端状态)</returns>
        public static (bool success, string message, User? user, Client? client, ClientStatus? clientStatus) CreateUserClient(ApplicationDbContext db, CreateUserClientRequest request)
        {
            if (db.Users.Any(u => u.Email == request.User.Email))
            {
                return (false, "Email already exists", null, null, null);
            }

            request.User.CreatedAt = DateTime.Now;
            request.User.UpdatedAt = DateTime.Now;
            db.Users.Add(request.User);
            db.SaveChanges();

            request.Client.UserId = request.User.Id;
            request.Client.CreatedAt = DateTime.Now;
            request.Client.UpdatedAt = DateTime.Now;

            var existingClient = db.Clients.FirstOrDefault(c => c.ClientId == request.Client.ClientId);
            if (existingClient != null)
            {
                existingClient.UserId = request.Client.UserId;
                existingClient.ClientName = request.Client.ClientName;
                existingClient.IsActive = request.Client.IsActive;
                existingClient.UpdatedAt = DateTime.Now;
                db.SaveChanges();
            }
            else
            {
                db.Clients.Add(request.Client);
                db.SaveChanges();
            }

            request.ClientStatus.ClientId = request.Client.Id;
            request.ClientStatus.CreatedAt = DateTime.Now;
            request.ClientStatus.UploadedAt = DateTime.Now;

            var existingStatus = db.ClientStatuses.FirstOrDefault(cs => cs.ClientId == request.ClientStatus.ClientId);
            if (existingStatus != null)
            {
                existingStatus.GameRegion = request.ClientStatus.GameRegion;
                existingStatus.IsLuxuryClothing = request.ClientStatus.IsLuxuryClothing;
                existingStatus.CurrentTask = request.ClientStatus.CurrentTask;
                existingStatus.Status = request.ClientStatus.Status;
                existingStatus.Screenshot = request.ClientStatus.Screenshot;
                existingStatus.UploadedAt = DateTime.Now;
                db.SaveChanges();
            }
            else
            {
                db.ClientStatuses.Add(request.ClientStatus);
                db.SaveChanges();
            }

            return (true, "User client created successfully", request.User, request.Client, request.ClientStatus);
        }
    }
}
