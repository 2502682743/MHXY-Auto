using Liang.Advertising;
using Liang.Advertising.Data;
using Liang.Advertising.Servers;
using Liang.Advertising.Services;
using Liang.Common;
using Liang.Common.Min;
using Liang.Model;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using OpenCvSharp.Text;
using System.IO;
using System.Security.Claims;
using TaskStatus = Liang.Model.TaskStatus;

var builder = WebApplication.CreateBuilder(args);
// 设置服务器监听地址为 0.0.0.0:5556
builder.WebHost.UseUrls("http://0.0.0.0:5556");

// 2. 添加 CORS 服务
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy
          .AllowAnyOrigin()
          .AllowAnyMethod()
          .AllowAnyHeader();
    });
});


// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add SignalR services
builder.Services.AddSignalR(options =>
{
    // 服务端每 30 秒发一次 ping，客户端超时 60 秒未响应即判定断开
    // （ClientTimeoutInterval 必须 >= KeepAliveInterval 的 2 倍）
    options.KeepAliveInterval = TimeSpan.FromSeconds(30);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
});

// Add Antiforgery services
builder.Services.AddAntiforgery();

// 鉴权：令牌认证 + 授权策略（使用框架内置的 AuthenticationHandler，无需额外 NuGet 包）
builder.Services.AddAuthentication(AuthServer.方案名)
    .AddScheme<AuthenticationSchemeOptions, TokenAuthHandler>(AuthServer.方案名, null);
builder.Services.AddAuthorization();

// Add database services
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        ServerVersion.AutoDetect(builder.Configuration.GetConnectionString("DefaultConnection"))
    ));

var app = builder.Build();

// 确保数据库已创建
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    // 先删除数据库，然后重新创建，确保表结构正确
    dbContext.Database.EnsureCreated();
    Console.WriteLine("Database created successfully with updated schema");
}

// 从配置中获取 GetUrlAddress 数组
app.UseCors("AllowAll");

// 鉴权管道：先解析令牌，再由下面的中间件统一拦截需要登录的接口
app.UseAuthentication();
app.UseAuthorization();

// 接口鉴权：除登录、注册与广告位外的 /api/* 全部要求有效令牌。
// 采用统一中间件而非逐个接口加 RequireAuthorization，避免新增接口时漏加保护。
var 匿名接口 = new[] { "/api/Login", "/api/CreateUser", "/api/advertisements" };
app.Use(async (ctx, next) =>
{
    string 路径 = (ctx.Request.Path.Value ?? string.Empty).TrimEnd('/');
    bool 需要鉴权 = 路径.StartsWith("/api", StringComparison.OrdinalIgnoreCase)
        && !匿名接口.Any(p => 路径.Equals(p, StringComparison.OrdinalIgnoreCase));

    if (需要鉴权)
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { success = false, message = "未授权：缺少或无效的访问令牌" });
            return;
        }

        // 横向越权防护：地址栏上的 userId 必须与令牌内的用户一致
        if (ctx.Request.Query.TryGetValue("userId", out var 查询用户)
            && int.TryParse(查询用户.ToString(), out int 参数用户)
            && AuthServer.取当前用户编号(ctx.User) is int 令牌用户
            && 参数用户 != 令牌用户)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { success = false, message = "禁止访问：userId 与访问令牌不一致" });
            return;
        }
    }

    await next();
});

// 添加全局错误处理中间件
app.UseErrorHandler();

// 添加防伪造中间件
app.UseAntiforgery();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

#region 通用工具接口
app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast")
.WithOpenApi();

// 添加一个新的接口来返回指定的 URL
app.MapGet("/getUrl", () =>
{
    var getUrlAddresses = app.Configuration.GetSection("GetUrlAddress").Get<string[]>();

    if (getUrlAddresses == null || getUrlAddresses.Length == 0)
    {
        return string.Empty;
    }
    var randomIndex = Random.Shared.Next(0, getUrlAddresses.Length);
    return getUrlAddresses[randomIndex];
})
.WithName("GetUrl")
.WithOpenApi();

app.MapGet("/getEncrypted", (string text) =>
{
    return SystemIdentifierAPI.GetEncryptedSystemFingerprint(text);
})
.WithName("GetEncrypted")
.WithOpenApi();

app.MapGet("/getDecrypted", (string text) =>
{
    return SystemIdentifierAPI.GetDecryptedNumber(text);
})
.WithName("GetDecrypted")
.WithOpenApi();

app.MapGet("/getVersionInfo", (string text) =>
{
    var GetVersionInfos = app.Configuration.GetSection("GetVersionInfo").Get<VersionInfo[]>();

    return GetVersionInfos?.FirstOrDefault(W => W.Name == text).ToJsonText();
})
.WithName("GetVersionInfo")
.RequireCors("AllowAll")
.WithOpenApi();
#endregion

#region 广告相关接口
// 添加数据库测试端点
app.MapGet("/api/advertisements", (ApplicationDbContext db) =>
{
    return db.Advertisements.ToList();
})
.WithName("GetAdvertisements")
.WithOpenApi();

// 添加创建广告的端点
app.MapPost("/api/advertisements", (ApplicationDbContext db, Advertisement ad) =>
{
    ad.CreatedAt = DateTime.Now;
    ad.IsActive = true;
    db.Advertisements.Add(ad);
    db.SaveChanges();
    return Results.Created($"/api/advertisements/{ad.Id}", ad);
})
.WithName("CreateAdvertisement")
.WithOpenApi();
#endregion

#region 用户相关接口

app.MapPost("/api/Login", (ApplicationDbContext db, User user, IConfiguration 配置) =>
{
    var (success, message, loginUser) = UserServer.Login(db, user.Email, user.Password);
    if (!success)
    {
        return Results.BadRequest(new { success, message });
    }

    // 历史数据里的密码为摘要直存，登录成功后自动升级为加盐哈希。
    // 升级只发生一次，之后按 PBKDF2 校验。
    if (!AuthServer.是加盐哈希(loginUser!.Password))
    {
        loginUser.Password = AuthServer.创建哈希(user.Password);
        loginUser.UpdatedAt = DateTime.Now;
        db.SaveChanges();
        Console.WriteLine($"[鉴权] 账号密码已升级为加盐哈希: {loginUser.Email}");
    }

    string 密钥 = AuthServer.获取签名密钥(配置);
    int 有效小时 = int.TryParse(配置["Auth:TokenHours"], out int 配置小时) && 配置小时 > 0
        ? 配置小时
        : AuthServer.默认有效期小时;
    string 令牌 = AuthServer.签发令牌(loginUser.Id, loginUser.Email, 密钥, 有效小时);
    long 过期时间 = DateTimeOffset.UtcNow.AddHours(有效小时).ToUnixTimeSeconds();

    return Results.Ok(new
    {
        success,
        message,
        userId = loginUser.Id,
        email = loginUser.Email,
        token = 令牌,
        expiresAt = 过期时间
    });
}).DisableAntiforgery();

app.MapGet("/api/GetUsers", (ApplicationDbContext db, string email = null) =>
{
    // 密码字段不下发：返回脱敏投影，避免摘要外泄（此接口曾被匿名调用直接读出所有密码）
    var 用户列表 = UserServer.GetUsers(db, email)
        .Select(u => new { u.Id, u.Email, u.CreatedAt, u.UpdatedAt });
    return Results.Ok(用户列表);
});

app.MapPost("/api/CreateUser", (ApplicationDbContext db, User user) =>
{
    var (success, message, createdUser) = UserServer.CreateUser(db, user);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    return Results.Created($"/api/users/{createdUser!.Id}", new { createdUser.Id, createdUser.Email, createdUser.CreatedAt });
});
#endregion

#region 客户端相关接口
app.MapGet("/api/GetClients", (ApplicationDbContext db, int userId, string? clientId = null) =>
{
    var (success, message, clients) = ClientServer.GetClients(db, userId, clientId);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    return Results.Ok(clients);
});

app.MapPost("/api/CreateClient", (ApplicationDbContext db, Client client) =>
{
    var (success, message, resultClient, isCreated) = ClientServer.CreateClient(db, client);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    if (isCreated)
    {
        return Results.Created($"/api/clients/{resultClient!.Id}", resultClient);
    }
    return Results.Ok(resultClient);
});

app.MapDelete("/api/DeleteClient", (ApplicationDbContext db, int userId, int clientId) =>
{
    var (success, message) = ClientServer.DeleteClient(db, userId, clientId);
    if (!success)
    {
        return Results.BadRequest(new { success, message });
    }
    return Results.Ok(new { success, message });
});
#endregion

#region 客户端状态相关接口
app.MapGet("/api/GetClientStatuses", (ApplicationDbContext db, int userId, string? clientId = null) =>
{
    var (success, message, clientStatuses) = ClientStatusServer.GetClientStatuses(db, userId, clientId);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    return Results.Ok(clientStatuses);
});

app.MapPost("/api/CreateClientStatus", (ApplicationDbContext db, ClientStatus clientStatus) =>
{
    var (success, message, resultStatus, isCreated) = ClientStatusServer.CreateClientStatus(db, clientStatus);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    if (isCreated)
    {
        return Results.Created($"/api/clientstatuses/{resultStatus!.Id}", resultStatus);
    }
    return Results.Ok(resultStatus);
});
#endregion

#region 用户客户端创建接口
app.MapPost("/api/CreateUserClient", (ApplicationDbContext db, CreateUserClientRequest request) =>
{
    var (success, message, user, client, clientStatus) = ClientStatusServer.CreateUserClient(db, request);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    return Results.Created($"/api/users/{user!.Id}", new
    {
        User = user,
        Client = client,
        ClientStatus = clientStatus
    });
});
#endregion

#region 任务状态相关接口
app.MapGet("/api/GetTaskStatuses", (ApplicationDbContext db, int userId) =>
{
    var (success, message, taskStatuses) = TaskStatusServer.GetTaskStatuses(db, userId);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    return Results.Ok(taskStatuses);
});

app.MapPost("/api/CreateTaskStatus", (ApplicationDbContext db, TaskStatus taskStatus) =>
{
    var (success, message, resultStatus, isCreated) = TaskStatusServer.CreateTaskStatus(db, taskStatus);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    if (isCreated)
    {
        return Results.Created($"/api/taskstatuses/{resultStatus!.Id}", resultStatus);
    }
    return Results.Ok(resultStatus);
});

app.MapDelete("/api/DeleteTaskStatusesByClientId", (ApplicationDbContext db, int clientId) =>
{
    try
    {
        if (!db.Clients.Any(c => c.Id == clientId))
        {
            return Results.BadRequest("Client with specified ClientId does not exist");
        }

        var (taskStatusCount, headPicCount) = TaskStatusServer.DeleteTaskStatusesByClientId(db, clientId);
        db.SaveChanges();

        return Results.Ok($"Successfully deleted {taskStatusCount} task statuses and {headPicCount} head pics for client {clientId}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"删除任务状态失败: {ex.Message}");
        return Results.BadRequest($"删除任务状态失败: {ex.Message}");
    }
});
#endregion

#region 头像相关接口
app.MapPost("/api/UploadHeadPic", async (ApplicationDbContext db, HttpRequest request) =>
{
    try
    {
        if (!request.HasFormContentType)
        {
            Console.WriteLine("Request is not form data");
            return Results.BadRequest("Request must be form data");
        }

        var form = await request.ReadFormAsync();

        var clientIdStr = form["clientId"].ToString();
        var Handle = form["Handle"].ToString();
        var StatusStr = form["Status"].ToString();
        var RepairStr = form["Repair"].ToString();
        var Name = form["Name"].ToString();
        var Title = form["Title"].ToString();
        var IscaptainStr = form["Iscaptain"].ToString();
        var IssetheadPicStr = form["IssetheadPic"].ToString();
        var HYZStr = form["HYZ"].ToString();
        var GoldCoinStr = form["GoldCoin"].ToString();
        var SilverCoinStr = form["SilverCoin"].ToString();
        var file = form.Files.FirstOrDefault();

        Console.WriteLine($"Received upload request: ClientId={clientIdStr}, Handle={Handle}, FileName={file?.FileName}, FileLength={file?.Length}");

        if (string.IsNullOrEmpty(clientIdStr))
        {
            Console.WriteLine("ClientId is required");
            return Results.BadRequest("ClientId is required");
        }

        if (!int.TryParse(clientIdStr, out int clientId))
        {
            Console.WriteLine("ClientId must be a valid integer");
            return Results.BadRequest("ClientId must be a valid integer");
        }

        if (string.IsNullOrEmpty(Handle))
        {
            Console.WriteLine("Handle is required");
            return Results.BadRequest("Handle is required");
        }

        if (file == null || file.Length == 0)
        {
            Console.WriteLine("File is required");
            return Results.BadRequest("File is required");
        }

        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream);
        var headPicBytes = memoryStream.ToArray();
        Console.WriteLine($"File read successfully, length: {headPicBytes.Length}");

        bool? Status = !string.IsNullOrEmpty(StatusStr) && bool.TryParse(StatusStr, out bool statusValue) ? statusValue : null;
        bool? Repair = !string.IsNullOrEmpty(RepairStr) && bool.TryParse(RepairStr, out bool repairValue) ? repairValue : null;
        bool? Iscaptain = !string.IsNullOrEmpty(IscaptainStr) && bool.TryParse(IscaptainStr, out bool iscaptainValue) ? iscaptainValue : null;
        bool? IssetheadPic = !string.IsNullOrEmpty(IssetheadPicStr) && bool.TryParse(IssetheadPicStr, out bool issetheadPicValue) ? issetheadPicValue : true;
        decimal? HYZ = !string.IsNullOrEmpty(HYZStr) && decimal.TryParse(HYZStr, out decimal hyzValue) ? hyzValue : null;
        decimal? GoldCoin = !string.IsNullOrEmpty(GoldCoinStr) && decimal.TryParse(GoldCoinStr, out decimal goldCoinValue) ? goldCoinValue : null;
        decimal? SilverCoin = !string.IsNullOrEmpty(SilverCoinStr) && decimal.TryParse(SilverCoinStr, out decimal silverCoinValue) ? silverCoinValue : null;

        var (success, message, taskStatus) = HeadPicServer.UploadHeadPic(db, clientId, Handle, Name, Title, Status, Repair, Iscaptain, IssetheadPic, HYZ, GoldCoin, SilverCoin, headPicBytes);
        if (!success)
        {
            return Results.BadRequest(message);
        }
        return Results.Ok(taskStatus);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"UploadHeadPic error: {ex.Message}");
        Console.WriteLine($"Stack trace: {ex.StackTrace}");
        return Results.BadRequest($"上传头像失败: {ex.Message}");
    }
}).DisableAntiforgery();

app.MapGet("/api/GetHeadPic", (ApplicationDbContext db, int clientId, string name) =>
{
    var (success, message, headPic) = HeadPicServer.GetHeadPic(db, clientId, name);
    if (!success)
    {
        if (message.Contains("not found"))
        {
            return Results.NotFound(message);
        }
        return Results.BadRequest(message);
    }
    return Results.File(headPic!, "image/jpeg");
});
#endregion

#region TaskStatusHeadPic 相关接口
app.MapGet("/api/GetTaskStatusHeadPics", (ApplicationDbContext db, int userId) =>
{
    var (success, message, headPics) = HeadPicServer.GetTaskStatusHeadPics(db, userId);
    if (!success)
    {
        return Results.BadRequest(message);
    }
    return Results.Ok(headPics);
});

app.MapDelete("/api/DeleteTaskStatusHeadPic", (ApplicationDbContext db, int taskStatusId) =>
{
    var (success, message) = HeadPicServer.DeleteTaskStatusHeadPic(db, taskStatusId);
    if (!success)
    {
        if (message.Contains("not found"))
        {
            return Results.NotFound(message);
        }
        return Results.BadRequest(message);
    }
    return Results.Ok(message);
});
#endregion

#region 客户端截图相关接口
app.MapPost("/api/UploadClientScreenshot", async (ApplicationDbContext db, HttpRequest request) =>
{
    try
    {
        if (!request.HasFormContentType)
        {
            Console.WriteLine("Request is not form data");
            return Results.BadRequest("Request must be form data");
        }

        var form = await request.ReadFormAsync();
        var clientIdStr = form["clientId"].ToString();
        var file = form.Files.FirstOrDefault();

        Console.WriteLine($"Received upload request: ClientId={clientIdStr}, FileName={file?.FileName}, FileLength={file?.Length}");

        if (string.IsNullOrEmpty(clientIdStr))
        {
            Console.WriteLine("ClientId is required");
            return Results.BadRequest("ClientId is required");
        }

        if (!int.TryParse(clientIdStr, out int clientId))
        {
            Console.WriteLine("ClientId must be a valid integer");
            return Results.BadRequest("ClientId must be a valid integer");
        }

        if (file == null || file.Length == 0)
        {
            Console.WriteLine("File is required");
            return Results.BadRequest("File is required");
        }

        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream);
        var screenshotBytes = memoryStream.ToArray();
        Console.WriteLine($"File read successfully, length: {screenshotBytes.Length}");

        var (success, message, screenshot) = ClientScreenshotServer.UploadClientScreenshot(db, clientId, screenshotBytes);
        if (!success)
        {
            return Results.BadRequest(message);
        }
        return Results.Ok(screenshot);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"UploadClientScreenshot error: {ex.Message}");
        Console.WriteLine($"Stack trace: {ex.StackTrace}");
        return Results.BadRequest($"上传客户端截图失败: {ex.Message}");
    }
}).DisableAntiforgery();

app.MapGet("/api/GetClientScreenshot", (ApplicationDbContext db, int clientId) =>
{
    var (success, message, screenshot) = ClientScreenshotServer.GetClientScreenshot(db, clientId);
    if (!success)
    {
        if (message.Contains("not found"))
        {
            return Results.NotFound(message);
        }
        return Results.BadRequest(message);
    }
    return Results.File(screenshot!, "image/jpeg");
});

app.MapDelete("/api/DeleteClientScreenshot", (ApplicationDbContext db, int clientId) =>
{
    var (success, message) = ClientScreenshotServer.DeleteClientScreenshot(db, clientId);
    if (!success)
    {
        if (message.Contains("not found"))
        {
            return Results.NotFound(message);
        }
        return Results.BadRequest(message);
    }
    return Results.Ok(message);
});
#endregion

#region 控制命令转发接口
app.MapPost("/api/SendCommand", async (ApplicationDbContext db, Microsoft.AspNetCore.SignalR.IHubContext<Liang.Advertising.Hubs.ChatHub> hubContext, SendCommandRequest request) =>
{
    try
    {
        var (success, message, client, connectionId) = CommandServer.GetClientConnectionInfo(
            db, request.ClientId, Liang.Advertising.Hubs.ChatHub._connectedUsers);

        if (!success)
        {
            if (message.Contains("不存在"))
                return Results.NotFound(message);
            return Results.BadRequest(message);
        }

        await hubContext.Clients.Client(connectionId!).SendAsync("ReceivePrivateMessage",
            "主控端", $"[{DateTime.Now:HH:mm:ss}] 控制命令: {request.Command}");

        Console.WriteLine($"发送控制命令到 {client!.ClientName}，连接ID: {connectionId}，命令: {request.Command}");
        return Results.Ok(new { Success = true, Message = $"命令 {request.Command} 已发送到 {client.ClientName}" });
    }
    catch (Exception ex)
    {
        Console.WriteLine($"发送命令失败: {ex.Message}");
        return Results.BadRequest($"发送命令失败: {ex.Message}");
    }
});
#endregion

#region 任务队列更新接口
app.MapPost("/api/UpdateTaskQueue", async (ApplicationDbContext db, Microsoft.AspNetCore.SignalR.IHubContext<Liang.Advertising.Hubs.ChatHub> hubContext, UpdateTaskQueueRequest request) =>
{
    try
    {
        var (success, message, client, connectionId) = CommandServer.GetClientConnectionInfo(
            db, request.ClientId, Liang.Advertising.Hubs.ChatHub._connectedUsers);

        if (!success)
        {
            if (message.Contains("不存在"))
                return Results.NotFound(message);
            return Results.BadRequest(message);
        }

        await hubContext.Clients.Client(connectionId!).SendAsync("ReceiveTaskQueueUpdate", request.TaskQueueJson);

        Console.WriteLine($"发送任务队列更新到 {client!.ClientName}，连接ID: {connectionId}");
        return Results.Ok(new { Success = true, Message = $"任务队列已更新到 {client.ClientName}" });
    }
    catch (Exception ex)
    {
        Console.WriteLine($"发送任务队列更新失败: {ex.Message}");
        return Results.BadRequest($"发送任务队列更新失败: {ex.Message}");
    }
});
#endregion

app.MapHub<Liang.Advertising.Hubs.ChatHub>("/chatHub");

app.Run();

#region API接口信息总结
/**********************************************************
 *                      API接口分类汇总                     *
 **********************************************************/

/* 1. 通用工具接口 */
// GET /weatherforecast         - 天气预测示例接口
// GET /getUrl                  - 从配置获取随机URL
// GET /getEncrypted            - 加密系统指纹
// GET /getDecrypted            - 解密数字
// GET /getVersionInfo          - 获取版本信息

/* 2. 广告相关接口 */
// GET /api/advertisements      - 获取广告列表
// POST /api/advertisements     - 创建广告

/* 3. 用户相关接口 - See <see cref="APIServers"/> 用户相关方法 */
// POST /api/CreateUser         - 创建用户

/* 4. 客户端相关接口 - See <see cref="APIServers"/> 客户端相关方法 */
// GET /api/GetClients          - 获取客户端列表
// POST /api/CreateClient       - 创建/更新客户端

/* 5. 客户端状态相关接口 - See <see cref="APIServers"/> 客户端状态相关方法 */
// GET /api/GetClientStatuses   - 获取客户端状态列表
// POST /api/CreateClientStatus - 创建/更新客户端状态

/* 6. 用户客户端创建接口 - See <see cref="ClientStatusServer.CreateUserClient"/> */
// POST /api/CreateUserClient   - 同时创建用户、客户端和客户端状态

/* 7. 任务状态相关接口 - See <see cref="APIServers"/> 任务状态相关方法 */
// GET /api/GetTaskStatuses     - 获取任务状态列表
// POST /api/CreateTaskStatus   - 创建/更新任务状态
// DELETE /api/DeleteTaskStatusesByClientId - 删除指定客户端的所有任务状态及关联头像

/* 8. 头像相关接口 - See <see cref="APIServers"/> 头像相关方法 */
// POST /api/UploadHeadPic      - 上传头像并创建/更新任务状态
// GET /api/GetHeadPic          - 获取角色头像

/* 9. TaskStatusHeadPic相关接口 - See <see cref="APIServers"/> TaskStatusHeadPic相关方法 */
// GET /api/GetTaskStatusHeadPics   - 获取头像记录列表
// DELETE /api/DeleteTaskStatusHeadPic - 删除头像记录
// POST /api/CreateTaskStatusHeadPic [已废弃] - 请使用 UploadHeadPic
// GET /api/GetTaskStatusHeadPicByTaskStatusId [已废弃] - 请使用 GetHeadPic

/* 10. 客户端截图相关接口 - See <see cref="APIServers"/> 客户端截图相关方法 */
// POST /api/UploadClientScreenshot   - 上传客户端截图
// GET /api/GetClientScreenshot       - 获取客户端截图
// DELETE /api/DeleteClientScreenshot - 删除客户端截图

/* 11. 控制命令接口 - See <see cref="CommandServer.GetClientConnectionInfo"/> */
// POST /api/SendCommand        - 通过SignalR发送控制命令到客户端

/* 12. SignalR Hub */
// /chatHub                     - 实时通信Hub

/**********************************************************
 *                      详细文档                          *
 **********************************************************/
// 详细接口说明和调用流程请参考 Servers 目录下的各 Server 类中的 XML 文档注释

#endregion

internal record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}