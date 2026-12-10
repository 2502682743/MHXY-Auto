using Liang.Advertising.Data;
using Liang.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Liang.Advertising.Hubs
{
    /// <summary>
    /// 聊天中心，处理实时通信。
    /// 需要有效访问令牌才能建立连接（令牌由 /api/Login 签发）。
    /// </summary>
    [Authorize]
    public class ChatHub : Hub
    {
        /// <summary>
        /// 数据库上下文
        /// </summary>
        private readonly ApplicationDbContext _dbContext;

        /// <summary>
        /// 存储连接的用户信息，键为连接ID，值为用户名
        /// </summary>
        public static readonly ConcurrentDictionary<string, string> _connectedUsers = new();

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="dbContext">数据库上下文</param>
        public ChatHub(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        /// <summary>
        /// 客户端连接时调用
        /// </summary>
        /// <returns></returns>
        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();
            Console.WriteLine($"客户端已连接: {Context.ConnectionId}");
            await Clients.All.SendAsync("ReceiveSystemMessage", "系统", $"用户 {Context.ConnectionId} 已连接，当前在线人数: {_connectedUsers.Count + 1}");
        }

        /// <summary>
        /// 客户端断开连接时调用
        /// </summary>
        /// <param name="exception">断开连接的异常信息</param>
        /// <returns></returns>
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            await base.OnDisconnectedAsync(exception);

            string? userName = null;
            _connectedUsers.TryRemove(Context.ConnectionId, out userName);

            Console.WriteLine($"客户端已断开: {Context.ConnectionId}, 用户名: {userName}");
            await Clients.All.SendAsync("ReceiveSystemMessage", "系统", $"用户 {(userName ?? Context.ConnectionId)} 已断开连接，当前在线人数: {_connectedUsers.Count}");

            // 客户端崩溃/断电/强杀/断网时不会调用 LeaveGroup，必须在这里兜底置离线，
            // 否则数据库 IsActive 残留 true，主控端会一直显示“假在线”。
            // 仅当该客户端已无任何连接时才置离线，避免多窗口/重连过程中误判。
            if (string.IsNullOrWhiteSpace(userName) || userName.Contains("MasterControl"))
                return;

            try
            {
                bool 仍有连接 = _connectedUsers.Values.Any(v => string.Equals(v, userName, StringComparison.OrdinalIgnoreCase));
                if (仍有连接)
                    return;

                var existingClient = _dbContext.Clients.FirstOrDefault(c => c.ClientId == userName);
                if (existingClient != null && existingClient.IsActive)
                {
                    existingClient.IsActive = false;
                    existingClient.UpdatedAt = DateTime.Now;
                    _dbContext.SaveChanges();
                    Console.WriteLine($"连接断开兜底：客户端 {userName} 已置为离线");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"连接断开置离线失败: {userName}, {ex.Message}");
            }
        }

        /// <summary>
        /// 发送消息给所有客户端
        /// </summary>
        /// <param name="user">发送消息的用户</param>
        /// <param name="message">消息内容</param>
        /// <returns></returns>
        public async Task SendMessage(string user, string message)
        {
            _connectedUsers[Context.ConnectionId] = user;
            await Clients.All.SendAsync("ReceiveMessage", user, message);
        }

        /// <summary>
        /// 发送私人消息给指定用户
        /// </summary>
        /// <param name="user">接收消息的用户标识符</param>
        /// <param name="message">消息内容</param>
        /// <returns></returns>
        public async Task SendPrivateMessage(string user, string message)
        {
            // 查找用户对应的连接ID
            var connectionId = _connectedUsers.FirstOrDefault(u => u.Value == user).Key;
            if (!string.IsNullOrEmpty(connectionId))
            {
                // 使用连接ID发送私人消息
                await Clients.Client(connectionId).SendAsync("ReceivePrivateMessage", Context.UserIdentifier ?? Context.ConnectionId, message);
                Console.WriteLine($"发送私人消息给用户 {user}，连接ID: {connectionId}，消息: {message}");
            }
            else
            {
                // 如果找不到用户，发送系统消息
                await Clients.Caller.SendAsync("ReceiveSystemMessage", "系统", $"用户 {user} 不在线");
                Console.WriteLine($"用户 {user} 不在线，无法发送私人消息");
            }
        }

        /// <summary>
        /// 加入指定群组
        /// </summary>
        /// <param name="user">用户名</param>
        /// <param name="groupName">群组名称（作为Email检索用户）</param>
        /// <returns></returns>
        public async Task JoinGroup(string user, string groupName, string ClientName)
        {
            // 群组名即账号邮箱，令牌里的邮箱才是该连接真正归属的账号。
            // 不校验的话，任何能登录的账号都能加入别人的群组，直接读写他名下的设备状态。
            string? 令牌邮箱 = Context.User?.FindFirst(ClaimTypes.Email)?.Value;
            if (!string.IsNullOrWhiteSpace(令牌邮箱)
                && !string.Equals(groupName, 令牌邮箱, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"拒绝入组：{user} 请求加入 {groupName}，令牌归属 {令牌邮箱}");
                throw new HubException("禁止加入其它账号的群组");
            }

            _connectedUsers[Context.ConnectionId] = user;
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            await Clients.Group(groupName).SendAsync("ReceiveMessage", "系统", $"{user} 加入了群组 {groupName}");
            if (user.Contains("MasterControl"))
                return;

            // 根据groupName（Email）查找用户
            var existingUser = _dbContext.Users.FirstOrDefault(u => u.Email == groupName);
            if (existingUser != null)
            {
                // 检查是否已存在该客户端
                var existingClient = _dbContext.Clients.FirstOrDefault(c => c.ClientId == user);
                if (existingClient == null)
                {
                    // 创建新客户端
                    var newClient = new Client
                    {
                        UserId = existingUser.Id,
                        ClientName = ClientName,
                        ClientId = user,
                        IsActive = true,
                        UpdatedAt = DateTime.Now
                    };
                    _dbContext.Clients.Add(newClient);
                    _dbContext.SaveChanges();
                    Console.WriteLine($"创建新客户端: {user}, 关联用户: {existingUser.Email}");
                }
                else if (!existingClient.IsActive)
                {
                    // 如果客户端存在但未激活，激活它
                    existingClient.IsActive = true;
                    existingClient.ClientName = ClientName;
                    existingClient.UpdatedAt = DateTime.Now;
                    _dbContext.SaveChanges();
                    Console.WriteLine($"激活客户端: {user}");
                }
            }
            else
            {
                Console.WriteLine($"未找到用户: {groupName}");
            }
        }

        /// <summary>
        /// 离开指定群组
        /// </summary>
        /// <param name="user">用户名</param>
        /// <param name="groupName">群组名称</param>
        /// <returns></returns>
        public async Task LeaveGroup(string user, string groupName)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
            await Clients.Group(groupName).SendAsync("ReceiveMessage", "系统", $"{user} 离开了群组 {groupName}");

            // 查找客户端并设置为非激活
            var existingClient = _dbContext.Clients.FirstOrDefault(c => c.ClientId == user);
            if (existingClient != null && existingClient.IsActive)
            {
                existingClient.IsActive = false;
                existingClient.UpdatedAt = DateTime.Now;
                _dbContext.SaveChanges();
                Console.WriteLine($"设置客户端为非激活: {user}");
            }
        }

        /// <summary>
        /// 发送消息给指定群组
        /// </summary>
        /// <param name="user">发送消息的用户（作为ClientId）</param>
        /// <param name="groupName">群组名称</param>
        /// <param name="message">消息内容（JSON格式的ClientStatus）</param>
        /// <returns></returns>
        public async Task SendMessageToGroup(string user, string groupName, string message)
        {
            _connectedUsers[Context.ConnectionId] = user;
            await Clients.Group(groupName).SendAsync("ReceiveMessage", user, message);

            // 尝试将message解析为ClientStatus对象
            try
            {
                // 查找客户端
                var existingClient = _dbContext.Clients.FirstOrDefault(c => c.ClientId == user);
                if (existingClient != null)
                {
                    // 解析JSON消息为ClientStatus对象
                    var clientStatus = JsonSerializer.Deserialize<ClientStatus>(message);
                    if (clientStatus != null)
                    {
                        // 设置ClientId为客户端的Id
                        clientStatus.ClientId = existingClient.Id;
                        clientStatus.UploadedAt = DateTime.Now;

                        // 能收到状态上报就说明客户端在线。
                        // 客户端断线重连后不会重新调用 JoinGroup，若不在这里恢复 IsActive，
                        // 断开一次后 IsActive 会永久停在 false（UpdatedAt 却一直在刷新），
                        // 主控端/前端就会把所有在线设备显示成离线。
                        if (!existingClient.IsActive)
                        {
                            existingClient.IsActive = true;
                            Console.WriteLine($"状态上报恢复在线: {user}");
                        }
                        existingClient.UpdatedAt = DateTime.Now;

                        // 检查是否已存在该客户端的状态记录
                        var existingStatus = _dbContext.ClientStatuses.FirstOrDefault(cs => cs.ClientId == clientStatus.ClientId);
                        if (existingStatus != null)
                        {
                            // 如果存在，更新现有记录
                            existingStatus.GameRegion = clientStatus.GameRegion;
                            existingStatus.IsLuxuryClothing = clientStatus.IsLuxuryClothing;
                            existingStatus.CurrentTask = clientStatus.CurrentTask;
                            existingStatus.Status = clientStatus.Status;
                            existingStatus.Screenshot = clientStatus.Screenshot;
                            existingStatus.UploadedAt = DateTime.Now;
                            _dbContext.SaveChanges();
                            Console.WriteLine($"更新客户端状态: {user}");
                        }
                        else
                        {
                            // 如果不存在，创建新记录
                            _dbContext.ClientStatuses.Add(clientStatus);
                            _dbContext.SaveChanges();
                            Console.WriteLine($"创建客户端状态: {user}");
                        }
                    }
                }
                else
                {
                    Console.WriteLine($"未找到客户端: {user}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"解析ClientStatus失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 获取当前在线用户列表
        /// </summary>
        /// <returns></returns>
        public async Task GetOnlineUsers()
        {
            var onlineUsers = _connectedUsers.Values.ToList();
            await Clients.Caller.SendAsync("ReceiveSystemMessage", "系统", $"当前在线用户: {string.Join(", ", onlineUsers)}");
        }

        /// <summary>
        /// 发送任务队列更新消息给指定客户端
        /// </summary>
        /// <param name="clientId">目标客户端ID</param>
        /// <param name="taskQueueJson">任务队列JSON数据</param>
        /// <returns></returns>
        public async Task SendTaskQueueUpdate(string clientId, string taskQueueJson)
        {
            var connectionId = _connectedUsers.FirstOrDefault(u => u.Value == clientId).Key;
            if (!string.IsNullOrEmpty(connectionId))
            {
                await Clients.Client(connectionId).SendAsync("ReceiveTaskQueueUpdate", taskQueueJson);
                Console.WriteLine($"发送任务队列更新给客户端 {clientId}，连接ID: {connectionId}");
            }
            else
            {
                await Clients.Caller.SendAsync("ReceiveSystemMessage", "系统", $"客户端 {clientId} 不在线");
                Console.WriteLine($"客户端 {clientId} 不在线，无法发送任务队列更新");
            }
        }

        /// <summary>
        /// 通过SignalR直接发送任务队列更新（供API调用）
        /// </summary>
        /// <param name="connectionId">连接ID</param>
        /// <param name="taskQueueJson">任务队列JSON数据</param>
        /// <returns></returns>
        public async Task SendTaskQueueUpdateByConnectionId(string connectionId, string taskQueueJson)
        {
            if (_connectedUsers.ContainsKey(connectionId))
            {
                await Clients.Client(connectionId).SendAsync("ReceiveTaskQueueUpdate", taskQueueJson);
                Console.WriteLine($"通过连接ID {connectionId} 发送任务队列更新");
            }
            else
            {
                Console.WriteLine($"连接ID {connectionId} 不存在");
            }
        }
    }

}
