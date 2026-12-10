using Liang.Common.Min;
using Liang.Model;
using Microsoft.AspNetCore.SignalR.Client;
using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using TaskStatus = Liang.Model.TaskStatus;

namespace Liang.Common.Win;

/// <summary>
/// 广告服务帮助类，用于与Liang.Advertising服务进行交互
/// </summary>
public class AdvertisingServiceHelper : IDisposable
{
    private readonly string _apiBaseUrl = "http://127.0.0.1:5556/";
    private readonly string _hubUrl = "http://127.0.0.1:5556/chatHub";
    //private readonly string _apiBaseUrl = "http://localhost:5556/";
    //private readonly string _hubUrl = "http://localhost:5556/chatHub";
    private HubConnection? _hubConnection;
    private HttpClient? _httpClient;

    // 鉴权：服务端开启令牌校验后，所有 HTTP 与 SignalR 请求都必须带访问令牌。
    // 未配置凭据时保持旧行为（不带令牌），兼容尚未开启鉴权的服务端。
    private string? _authEmail;
    private string? _authPassword;
    private string? _accessToken;
    private long _accessTokenExpireUnix;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    // 断线兜底重连：WithAutomaticReconnect 只重试 4 次（0/2/5/30 秒，约 37 秒窗口），
    // 次数耗尽后进入 Closed 就彻底不再连接，主控端会永久显示离线。这里无限重试兜底。
    private readonly object _reconnectLock = new();
    private volatile bool _disposed;
    private volatile bool _主动断开;
    private volatile bool _正在手动重连;
    private string? _lastJoinUser;
    private string? _lastJoinGroup;

    // 事件定义
    public event Action<string, string>? MessageReceived;
    public event Action<string, string>? SystemMessageReceived;
    public event Action<string, string>? PrivateMessageReceived;
    public event Action<string>? TaskQueueUpdateReceived;
    public event Action? ConnectionClosed;
    public event Action? ConnectionReconnected;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="authEmail">服务端登录账号（为空则不带令牌，兼容未开启鉴权的服务端）</param>
    /// <param name="authPassword">服务端登录密码</param>
    public AdvertisingServiceHelper(string? authEmail = null, string? authPassword = null)
    {
        _authEmail = authEmail;
        _authPassword = authPassword;
        InitializeHttpClient();
        InitializeSignalR();
    }

    /// <summary>
    /// 设置服务端登录凭据（构造之后再提供凭据时使用）
    /// </summary>
    public void SetCredentials(string? email, string? password)
    {
        _authEmail = email;
        _authPassword = password;

        // 凭据变更后旧令牌作废，下一次请求会重新登录
        _accessToken = null;
        _accessTokenExpireUnix = 0;
    }

    /// <summary>
    /// 当前登录账号的编号（登录成功后才有值）
    /// </summary>
    public int? UserId { get; private set; }

    /// <summary>
    /// 当前登录账号的邮箱（登录成功后才有值）
    /// </summary>
    public string? AuthEmail => _authEmail;

    /// <summary>
    /// 初始化HttpClient
    /// </summary>
    private void InitializeHttpClient()
    {
        // 通过消息处理器统一注入令牌，各处业务调用无需感知鉴权
        var handler = new TokenInjectHandler(this) { InnerHandler = new HttpClientHandler() };
        _httpClient = new HttpClient(handler);
        _httpClient.BaseAddress = new Uri(_apiBaseUrl);
        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        // 设置超时时间，避免长时间挂起
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
    }

    /// <summary>
    /// 确保持有有效访问令牌。未配置凭据时返回 null（不带令牌）。
    /// 令牌临近过期（提前 5 分钟）或缺失时自动重新登录。
    /// </summary>
    internal async Task<string?> EnsureTokenAsync()
    {
        if (string.IsNullOrWhiteSpace(_authEmail) || string.IsNullOrWhiteSpace(_authPassword))
            return null;

        if (!string.IsNullOrEmpty(_accessToken) &&
            DateTimeOffset.UtcNow.ToUnixTimeSeconds() < _accessTokenExpireUnix - 300)
        {
            return _accessToken;
        }

        await _tokenLock.WaitAsync();
        try
        {
            // 双检：并发请求时只让一个去登录
            if (!string.IsNullOrEmpty(_accessToken) &&
                DateTimeOffset.UtcNow.ToUnixTimeSeconds() < _accessTokenExpireUnix - 300)
            {
                return _accessToken;
            }

            string 请求体 = JsonSerializer.Serialize(new { Email = _authEmail, Password = _authPassword });
            using var 内容 = new StringContent(请求体, Encoding.UTF8, "application/json");
            using HttpResponseMessage 响应 = await _httpClient!.PostAsync("/api/Login", 内容);

            string 响应文本 = await 响应.Content.ReadAsStringAsync();
            if (!响应.IsSuccessStatusCode)
            {
                Console.WriteLine($"[鉴权] 登录失败：HTTP {(int)响应.StatusCode} {响应文本}");
                return null;
            }

            using var 文档 = JsonDocument.Parse(响应文本);
            JsonElement 根 = 文档.RootElement;

            if (根.TryGetProperty("token", out JsonElement 令牌节点))
                _accessToken = 令牌节点.GetString();

            if (根.TryGetProperty("expiresAt", out JsonElement 过期节点) && 过期节点.TryGetInt64(out long 过期))
                _accessTokenExpireUnix = 过期;
            else
                _accessTokenExpireUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 3600;

            if (根.TryGetProperty("userId", out JsonElement 用户节点) && 用户节点.TryGetInt32(out int 用户编号))
                UserId = 用户编号;

            if (string.IsNullOrEmpty(_accessToken))
            {
                Console.WriteLine("[鉴权] 登录响应中缺少 token 字段，服务端可能仍是旧版本");
                return null;
            }

            Console.WriteLine($"[鉴权] 登录成功：{_authEmail}，令牌有效至 {DateTimeOffset.FromUnixTimeSeconds(_accessTokenExpireUnix).LocalDateTime:yyyy-MM-dd HH:mm:ss}");
            return _accessToken;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[鉴权] 登录异常：{ex.Message}");
            return null;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    /// <summary>
    /// 令牌注入处理器：除登录接口外，自动为每个请求附加 Authorization 头，
    /// 令牌失效（401）时清除缓存并重试一次。
    /// </summary>
    private sealed class TokenInjectHandler : DelegatingHandler
    {
        private readonly AdvertisingServiceHelper _所有者;

        public TokenInjectHandler(AdvertisingServiceHelper 所有者)
        {
            _所有者 = 所有者;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            bool 是登录请求 = request.RequestUri?.AbsolutePath
                .Contains("/api/Login", StringComparison.OrdinalIgnoreCase) == true;

            if (!是登录请求)
            {
                string? 令牌 = await _所有者.EnsureTokenAsync();
                if (!string.IsNullOrEmpty(令牌))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", 令牌);
            }

            HttpResponseMessage 响应 = await base.SendAsync(request, cancellationToken);

            // 令牌过期或服务端更换了签名密钥：作废缓存，重新登录后再试一次
            if (响应.StatusCode == System.Net.HttpStatusCode.Unauthorized && !是登录请求
                && request.RequestUri != null)
            {
                响应.Dispose();
                _所有者._accessToken = null;
                _所有者._accessTokenExpireUnix = 0;

                string? 新令牌 = await _所有者.EnsureTokenAsync();
                if (!string.IsNullOrEmpty(新令牌))
                {
                    using var 重试请求 = await 复制请求(request);
                    重试请求.Headers.Authorization = new AuthenticationHeaderValue("Bearer", 新令牌);
                    return await base.SendAsync(重试请求, cancellationToken);
                }

                // 无凭据可重新登录时，把原始的 401 结果以空内容返回，交由上层 EnsureSuccessStatusCode 抛出
                return new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized);
            }

            return 响应;
        }

        private static async Task<HttpRequestMessage> 复制请求(HttpRequestMessage 原始)
        {
            var 副本 = new HttpRequestMessage(原始.Method, 原始.RequestUri);
            if (原始.Content != null)
            {
                byte[] 内容字节 = await 原始.Content.ReadAsByteArrayAsync();
                副本.Content = new ByteArrayContent(内容字节);
                foreach (var 头 in 原始.Content.Headers)
                    副本.Content.Headers.TryAddWithoutValidation(头.Key, 头.Value);
            }
            foreach (var 头 in 原始.Headers)
                副本.Headers.TryAddWithoutValidation(头.Key, 头.Value);
            return 副本;
        }
    }

    /// <summary>
    /// 初始化SignalR连接
    /// </summary>
    private void InitializeSignalR()
    {
        _hubConnection = new HubConnectionBuilder()
            .WithUrl(_hubUrl, options =>
            {
                // WebSocket / SSE 无法携带请求头，SignalR 会把令牌放入 access_token 查询参数，
                // 服务端认证处理器两种来源都支持。
                options.AccessTokenProvider = () => EnsureTokenAsync();
            })
            .WithAutomaticReconnect(new[] { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30) })
            .Build();

        _hubConnection.On<string, string>("ReceiveMessage", (user, message) =>
        {
            MessageReceived?.Invoke(user, message);
        });

        _hubConnection.On<string, string>("ReceiveSystemMessage", (type, message) =>
        {
            SystemMessageReceived?.Invoke(type, message);
        });

        _hubConnection.On<string, string>("ReceivePrivateMessage", (user, message) =>
        {
            PrivateMessageReceived?.Invoke(user, message);
        });

        _hubConnection.On<string>("ReceiveTaskQueueUpdate", (taskQueueJson) =>
        {
            TaskQueueUpdateReceived?.Invoke(taskQueueJson);
        });

        _hubConnection.Closed += (error) =>
        {
            try
            {
                ConnectionClosed?.Invoke();
            }
            catch (Exception ex)
            {
                // 忽略异常
            }

            // 主动断开或已释放时不重连，避免程序退出后仍在后台反复连接
            if (_disposed || _主动断开)
                return Task.CompletedTask;

            // 放到后台执行，不阻塞 SignalR 的内部回调
            _ = Task.Run(手动重连);
            return Task.CompletedTask;
        };

        _hubConnection.Reconnected += async (connectionId) =>
        {
            try
            {
                ConnectionReconnected?.Invoke();
            }
            catch (Exception ex)
            {
                // 忽略异常
            }

            // 自动重连成功同样会丢失群组关系（Groups 是按连接维护的），
            // 不补发 JoinGroup 就收不到组消息，服务端也拿不到重新入组的时机。
            if (!string.IsNullOrEmpty(_lastJoinUser) && !string.IsNullOrEmpty(_lastJoinGroup))
            {
                try
                {
                    await JoinGroupAsync(_lastJoinUser, _lastJoinGroup);
                    Console.WriteLine($"[SignalR] 自动重连成功，已重新加入群组 {_lastJoinGroup}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignalR] 自动重连后重新入组失败：{ex.Message}");
                }
            }
        };

        _hubConnection.Reconnecting += async (error) =>
        {
            try
            {
                // 连接断开，正在重连
            }
            catch (Exception ex)
            {
                // 忽略异常
            }
            await Task.CompletedTask;
        };
    }

    /// <summary>
    /// 连接到SignalR Hub
    /// </summary>
    /// <returns></returns>
    public async Task ConnectAsync()
    {
        _主动断开 = false;
        if (_hubConnection?.State != HubConnectionState.Connected)
        {
            try
            {
                await _hubConnection!.StartAsync();
            }
            catch
            {
                // 首次连接失败（客户端先启动、服务端未就绪、网络未通）同样进入兜底重连，
                // 否则启动早了一步就永久不再连接
                if (!_disposed && !_主动断开)
                    _ = Task.Run(手动重连);
                throw;
            }
        }
    }

    /// <summary>
    /// 断开与SignalR Hub的连接
    /// </summary>
    /// <returns></returns>
    public async Task DisconnectAsync()
    {
        _主动断开 = true;
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.StopAsync();
        }
    }

    /// <summary>
    /// 断线兜底重连：自动重连次数耗尽进入 Closed 后，无限重试直到连上或对象被释放。
    /// 重连成功后必须补发 JoinGroup —— 新连接不在原群组里，不补就收不到组消息，
    /// 服务端也会因为没重新入组而缺少在线状态的恢复来源。
    /// </summary>
    private async Task 手动重连()
    {
        lock (_reconnectLock)
        {
            if (_正在手动重连)
                return;
            _正在手动重连 = true;
        }

        try
        {
            int 尝试次数 = 0;
            while (!_disposed && !_主动断开)
            {
                // 退避：1/2/4/8/16/30/30... 秒，避免服务端未就绪时高频冲击
                int 等待秒 = Math.Min(30, 1 << Math.Min(尝试次数, 5));
                尝试次数++;
                await Task.Delay(TimeSpan.FromSeconds(等待秒));

                if (_disposed || _主动断开)
                    return;

                // 自动重连可能已经恢复了连接，这里只在 Disconnected 时补连
                if (_hubConnection!.State != HubConnectionState.Disconnected)
                    continue;

                try
                {
                    await _hubConnection.StartAsync();

                    if (!string.IsNullOrEmpty(_lastJoinUser) && !string.IsNullOrEmpty(_lastJoinGroup))
                        await JoinGroupAsync(_lastJoinUser, _lastJoinGroup);

                    Console.WriteLine($"[SignalR] 断线重连成功，尝试次数={尝试次数}");
                    return;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignalR] 断线重连失败，尝试次数={尝试次数}：{ex.Message}");
                }
            }
        }
        finally
        {
            _正在手动重连 = false;
        }
    }

    /// <summary>
    /// 发送消息到所有客户端
    /// </summary>
    /// <param name="user">用户名</param>
    /// <param name="message">消息内容</param>
    /// <returns></returns>
    public async Task SendMessageAsync(string user, string message)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.SendAsync("SendMessage", user, message);
        }
    }

    /// <summary>
    /// 发送私人消息给指定用户
    /// </summary>
    /// <param name="user">接收消息的用户</param>
    /// <param name="message">消息内容</param>
    /// <returns></returns>
    public async Task SendPrivateMessageAsync(string user, string message)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.SendAsync("SendPrivateMessage", user, message);
        }
    }

    /// <summary>
    /// 加入指定群组
    /// </summary>
    /// <param name="user">用户名（作为ClientId）</param>
    /// <param name="groupName">群组名称（作为Email）</param>
    /// <returns></returns>
    public async Task JoinGroupAsync(string user, string groupName)
    {
        // 记住最后一次入组参数，断线重连后用它恢复群组
        _lastJoinUser = user;
        _lastJoinGroup = groupName;

        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.SendAsync("JoinGroup", user, groupName, Environment.MachineName);
        }
    }

    /// <summary>
    /// 离开指定群组
    /// </summary>
    /// <param name="user">用户名</param>
    /// <param name="groupName">群组名称</param>
    /// <returns></returns>
    public async Task LeaveGroupAsync(string user, string groupName)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.SendAsync("LeaveGroup", user, groupName);
        }
    }

    /// <summary>
    /// 发送消息到指定群组
    /// </summary>
    /// <param name="user">用户名（作为ClientId）</param>
    /// <param name="groupName">群组名称</param>
    /// <param name="clientStatus">客户端状态对象</param>
    /// <returns></returns>
    public async Task SendMessageToGroupAsync(string user, string groupName, ClientStatus clientStatus)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            string message = JsonSerializer.Serialize(clientStatus);
            await _hubConnection.SendAsync("SendMessageToGroup", user, groupName, message);
        }
    }

    /// <summary>
    /// 获取在线用户列表
    /// </summary>
    /// <returns></returns>
    public async Task GetOnlineUsersAsync()
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.SendAsync("GetOnlineUsers");
        }
    }

    /// <summary>
    /// 获取随机URL
    /// </summary>
    /// <returns></returns>
    public async Task<string> GetRandomUrlAsync()
    {
        HttpResponseMessage response = await _httpClient!.GetAsync("/getUrl");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// 获取加密的系统指纹
    /// </summary>
    /// <param name="text">输入文本</param>
    /// <returns></returns>
    public async Task<string> GetEncryptedSystemFingerprintAsync(string text)
    {
        HttpResponseMessage response = await _httpClient!.GetAsync($"/getEncrypted?text={Uri.EscapeDataString(text)}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// 获取解密的数字
    /// </summary>
    /// <param name="text">加密文本</param>
    /// <returns></returns>
    public async Task<string> GetDecryptedNumberAsync(string text)
    {
        HttpResponseMessage response = await _httpClient!.GetAsync($"/getDecrypted?text={Uri.EscapeDataString(text)}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// 获取版本信息
    /// </summary>
    /// <param name="name">版本名称</param>
    /// <returns></returns>
    public async Task<string> GetVersionInfoAsync(string name)
    {
        HttpResponseMessage response = await _httpClient!.GetAsync($"/getVersionInfo?text={Uri.EscapeDataString(name)}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// 获取广告列表
    /// </summary>
    /// <returns></returns>
    public async Task<List<Advertisement>> GetAdvertisementsAsync()
    {
        HttpResponseMessage response = await _httpClient!.GetAsync("/api/advertisements");
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        return json.JsonToT<List<Advertisement>>();
    }

    /// <summary>
    /// 创建广告
    /// </summary>
    /// <param name="ad">广告对象</param>
    /// <returns></returns>
    public async Task<Advertisement> CreateAdvertisementAsync(Advertisement ad)
    {
        string json = JsonSerializer.Serialize(ad);
        HttpResponseMessage response = await _httpClient!.PostAsync("/api/advertisements", new StringContent(json, Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        string responseJson = await response.Content.ReadAsStringAsync();
        return json.JsonToT<Advertisement>();
    }

    /// <summary>
    /// 获取用户列表
    /// </summary>
    /// <param name="email">可选的邮箱过滤</param>
    /// <returns></returns>
    public async Task<List<User>> GetUsersAsync(string email = null)
    {
        string url = "/api/GetUsers";
        if (!string.IsNullOrEmpty(email))
        {
            url += $"?email={Uri.EscapeDataString(email)}";
        }
        HttpResponseMessage response = await _httpClient!.GetAsync(url);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        return json.JsonToT<List<User>>();
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    /// <param name="user">用户对象</param>
    /// <returns></returns>
    public async Task<User> CreateUserAsync(User user)
    {
        string json = JsonSerializer.Serialize(user);
        HttpResponseMessage response = await _httpClient!.PostAsync("/api/CreateUser", new StringContent(json, Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        string responseJson = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<User>(responseJson) ?? throw new Exception("Failed to create user");
    }

    /// <summary>
    /// 获取客户端列表
    /// </summary>
    /// <param name="userId">用户ID（必填）</param>
    /// <param name="clientId">客户端标识字符串（可选，用于筛选特定客户端）</param>
    /// <returns></returns>
    public async Task<List<Client>> GetClientsAsync(int userId, string? clientId = null)
    {
        string url = $"/api/GetClients?userId={userId}";
        if (!string.IsNullOrEmpty(clientId))
        {
            url += $"&clientId={Uri.EscapeDataString(clientId)}";
        }
        HttpResponseMessage response = await _httpClient!.GetAsync(url);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        return json.JsonToT<List<Client>>();
    }

    /// <summary>
    /// 创建客户端
    /// </summary>
    /// <param name="client">客户端对象</param>
    /// <returns></returns>
    public async Task<Client> CreateClientAsync(Client client)
    {
        string json = JsonSerializer.Serialize(client);
        HttpResponseMessage response = await _httpClient!.PostAsync("/api/CreateClient", new StringContent(json, Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        string responseJson = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<Client>(responseJson) ?? throw new Exception("Failed to create client");
    }

    /// <summary>
    /// 获取客户端状态列表
    /// </summary>
    /// <param name="userId">用户ID（必填）</param>
    /// <param name="clientId">客户端标识字符串（可选，用于筛选特定客户端状态）</param>
    /// <returns></returns>
    public async Task<List<ClientStatus>> GetClientStatusesAsync(int userId, string? clientId = null)
    {
        string url = $"/api/GetClientStatuses?userId={userId}";
        if (!string.IsNullOrEmpty(clientId))
        {
            url += $"&clientId={Uri.EscapeDataString(clientId)}";
        }
        HttpResponseMessage response = await _httpClient!.GetAsync(url);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        return json.JsonToT<List<ClientStatus>>();
    }

    /// <summary>
    /// 创建客户端状态
    /// </summary>
    /// <param name="clientStatus">客户端状态对象</param>
    /// <returns></returns>
    public async Task<ClientStatus> CreateClientStatusAsync(ClientStatus clientStatus)
    {
        string json = JsonSerializer.Serialize(clientStatus);
        HttpResponseMessage response = await _httpClient!.PostAsync("/api/CreateClientStatus", new StringContent(json, Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        string responseJson = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ClientStatus>(responseJson) ?? throw new Exception("Failed to create client status");
    }

    /// <summary>
    /// 同时创建用户、客户端和客户端状态
    /// </summary>
    /// <param name="request">创建请求对象</param>
    /// <returns></returns>
    public async Task<object> CreateUserClientAsync(CreateUserClientRequest request)
    {
        string json = JsonSerializer.Serialize(request);
        HttpResponseMessage response = await _httpClient!.PostAsync("/api/CreateUserClient", new StringContent(json, Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        string responseJson = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<object>(responseJson) ?? throw new Exception("Failed to create user client");
    }

    /// <summary>
    /// 获取任务状态列表
    /// </summary>
    /// <param name="userId">用户ID（必填）</param>
    /// <returns></returns>
    public async Task<List<TaskStatus>> GetTaskStatusesAsync(int userId)
    {
        string url = $"/api/GetTaskStatuses?userId={userId}";
        HttpResponseMessage response = await _httpClient!.GetAsync(url);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();
        return json.JsonToT<List<TaskStatus>>();
    }

    /// <summary>
    /// 创建或更新任务状态
    /// </summary>
    /// <param name="taskStatus">任务状态对象</param>
    /// <returns></returns>
    public async Task<TaskStatus> CreateTaskStatusAsync(TaskStatus taskStatus)
    {
        string json = JsonSerializer.Serialize(taskStatus);
        HttpResponseMessage response = await _httpClient!.PostAsync("/api/CreateTaskStatus", new StringContent(json, Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        string responseJson = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<TaskStatus>(responseJson) ?? throw new Exception("Failed to create task status");
    }

    /// <summary>
    /// 根据客户端ID删除任务状态
    /// </summary>
    /// <param name="clientId">客户端ID</param>
    /// <returns></returns>
    public async Task<string> DeleteTaskStatusesByClientIdAsync(int clientId)
    {
        HttpResponseMessage response = await _httpClient!.DeleteAsync($"/api/DeleteTaskStatusesByClientId?clientId={clientId}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// 上传头像
    /// </summary>
    /// <param name="taskStatus">任务状态对象</param>
    /// <param name="filePath">头像文件路径</param>
    /// <returns></returns>
    public async Task<TaskStatus> UploadHeadPicAsync(TaskStatus taskStatus, string filePath)
    {
        try
        {
            // 检查文件是否存在
            if (!File.Exists(filePath))
            {
                throw new Exception($"File not found: {filePath}");
            }

            using var formData = new MultipartFormDataContent();
            formData.Add(new StringContent(taskStatus.ClientId.ToString()), "clientId");
            formData.Add(new StringContent(taskStatus.HandleValue.ToString()), "Handle");
            formData.Add(new StringContent(taskStatus.Status?.ToString() ?? ""), "Status");
            formData.Add(new StringContent(taskStatus.Repair?.ToString() ?? ""), "Repair");
            formData.Add(new StringContent(taskStatus.Name ?? ""), "Name");
            formData.Add(new StringContent(taskStatus.Title ?? ""), "Title");
            formData.Add(new StringContent(taskStatus.Iscaptain?.ToString() ?? ""), "Iscaptain");
            formData.Add(new StringContent(taskStatus.IssetheadPic?.ToString() ?? ""), "IssetheadPic");
            formData.Add(new StringContent(taskStatus.HYZ?.ToString() ?? ""), "HYZ");
            formData.Add(new StringContent(taskStatus.GoldCoin?.ToString() ?? ""), "GoldCoin");
            formData.Add(new StringContent(taskStatus.SilverCoin?.ToString() ?? ""), "SilverCoin");
            
            var fileStream = File.OpenRead(filePath);
            formData.Add(new StreamContent(fileStream), "file", Path.GetFileName(filePath));
            
            // 发送请求
            var requestUri = new Uri($"{_apiBaseUrl}api/UploadHeadPic");
            HttpResponseMessage response = await _httpClient!.PostAsync(requestUri, formData);
            
            // 检查响应
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Upload failed with status code: {response.StatusCode}, message: {errorContent}");
            }
            
            string responseJson = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<TaskStatus>(responseJson);
            
            if (result == null)
            {
                throw new Exception("Failed to deserialize response");
            }
            
            return result;
        }
        catch (Exception ex)
        {
            // 记录错误
            Console.WriteLine($"UploadHeadPicAsync error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// 获取头像
    /// </summary>
    /// <param name="clientId">客户端ID</param>
    /// <param name="name">角色名称</param>
    /// <param name="outputPath">输出文件路径</param>
    /// <returns></returns>
    public async Task<bool> GetHeadPicAsync(int clientId, string name, string outputPath)
    {
        HttpResponseMessage response = await _httpClient!.GetAsync($"/api/GetHeadPic?clientId={clientId}&name={Uri.EscapeDataString(name ?? "")}");
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }
        
        using var stream = await response.Content.ReadAsStreamAsync();
        using var fileStream = File.Create(outputPath);
        await stream.CopyToAsync(fileStream);
        return true;
    }

    /// <summary>
    /// 上传客户端截图
    /// </summary>
    /// <param name="clientId">客户端ID</param>
    /// <param name="filePath">截图文件路径</param>
    /// <returns></returns>
    public async Task<ClientCcreenshot> UploadClientScreenshotAsync(int clientId, string filePath)
    {
        try
        {
            // 检查文件是否存在
            if (!File.Exists(filePath))
            {
                throw new Exception($"File not found: {filePath}");
            }

            using var formData = new MultipartFormDataContent();
            formData.Add(new StringContent(clientId.ToString()), "clientId");
            
            var fileStream = File.OpenRead(filePath);
            formData.Add(new StreamContent(fileStream), "file", Path.GetFileName(filePath));
            
            // 发送请求
            var requestUri = new Uri($"{_apiBaseUrl}api/UploadClientScreenshot");
            HttpResponseMessage response = await _httpClient!.PostAsync(requestUri, formData);
            
            // 检查响应
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Upload failed with status code: {response.StatusCode}, message: {errorContent}");
            }
            
            string responseJson = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<ClientCcreenshot>(responseJson);
            
            if (result == null)
            {
                throw new Exception("Failed to deserialize response");
            }
            
            return result;
        }
        catch (Exception ex)
        {
            // 记录错误
            Console.WriteLine($"UploadClientScreenshotAsync error: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// 获取客户端截图
    /// </summary>
    /// <param name="clientId">客户端ID</param>
    /// <param name="outputPath">输出文件路径</param>
    /// <returns></returns>
    public async Task<bool> GetClientScreenshotAsync(int clientId, string outputPath)
    {
        HttpResponseMessage response = await _httpClient!.GetAsync($"/api/GetClientScreenshot?clientId={clientId}");
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }
        
        using var stream = await response.Content.ReadAsStreamAsync();
        using var fileStream = File.Create(outputPath);
        await stream.CopyToAsync(fileStream);
        return true;
    }

    /// <summary>
    /// 获取客户端截图（返回Base64字符串）
    /// </summary>
    /// <param name="clientId">客户端ID</param>
    /// <returns></returns>
    public async Task<string> GetClientScreenshotAsync(int clientId)
    {
        HttpResponseMessage response = await _httpClient!.GetAsync($"/api/GetClientScreenshot?clientId={clientId}");
        if (!response.IsSuccessStatusCode)
        {
            return string.Empty;
        }
        
        using var stream = await response.Content.ReadAsStreamAsync();
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);
        byte[] imageBytes = memoryStream.ToArray();
        return Convert.ToBase64String(imageBytes);
    }

    /// <summary>
    /// 删除客户端截图
    /// </summary>
    /// <param name="clientId">客户端ID</param>
    /// <returns></returns>
    public async Task<string> DeleteClientScreenshotAsync(int clientId)
    {
        HttpResponseMessage response = await _httpClient!.DeleteAsync($"/api/DeleteClientScreenshot?clientId={clientId}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// SignalR连接状态
    /// </summary>
    public HubConnectionState? ConnectionState => _hubConnection?.State;

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        // 同步处理异步Dispose
        try
        {
            _hubConnection?.DisposeAsync().AsTask().Wait();
        }
        catch (Exception ex)
        {
            // 捕获并忽略Dispose过程中的异常，避免影响程序退出
        }
        _httpClient?.Dispose();
    }

    /// <summary>
    /// 异步释放资源
    /// </summary>
    /// <returns></returns>
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_hubConnection != null)
        {
            try
            {
                await _hubConnection.DisposeAsync();
            }
            catch (Exception ex)
            {
                // 捕获并忽略Dispose过程中的异常，避免影响程序退出
            }
        }
        _httpClient?.Dispose();
    }
}

/// <summary>
/// 创建用户客户端请求
/// </summary>
public class CreateUserClientRequest
{
    public User User { get; set; }
    public Client Client { get; set; }
    public ClientStatus ClientStatus { get; set; }
}
