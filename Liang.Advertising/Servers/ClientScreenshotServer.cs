using Liang.Advertising.Data;
using Liang.Model;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 客户端截图相关服务
    /// </summary>
    public static class ClientScreenshotServer
    {
        /// <summary>
        /// 上传客户端截图
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID</param>
        /// <param name="screenshotBytes">截图字节数组</param>
        /// <returns>元组：(是否成功, 消息, 客户端截图对象)</returns>
        public static (bool success, string message, ClientCcreenshot? screenshot) UploadClientScreenshot(ApplicationDbContext db, int clientId, byte[] screenshotBytes)
        {
            if (!db.Clients.Any(c => c.Id == clientId))
            {
                return (false, "Client with specified ClientId does not exist", null);
            }

            if (screenshotBytes.Length == 0)
            {
                return (false, "File is empty", null);
            }

            var clientScreenshot = db.ClientScreenshots.FirstOrDefault(cs => cs.ClientId == clientId);
            if (clientScreenshot != null)
            {
                clientScreenshot.Screenshot = screenshotBytes;
                clientScreenshot.UpdatedAt = DateTime.Now;
                Console.WriteLine($"Updating existing client screenshot: {clientScreenshot.Id}");
            }
            else
            {
                clientScreenshot = new ClientCcreenshot
                {
                    ClientId = clientId,
                    Screenshot = screenshotBytes,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                db.ClientScreenshots.Add(clientScreenshot);
                Console.WriteLine("Creating new client screenshot");
            }

            db.SaveChanges();
            Console.WriteLine("SaveChanges completed successfully");
            return (true, "Client screenshot uploaded successfully", clientScreenshot);
        }

        /// <summary>
        /// 获取客户端截图
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID</param>
        /// <returns>元组：(是否成功, 消息, 截图字节数组)</returns>
        public static (bool success, string message, byte[]? screenshot) GetClientScreenshot(ApplicationDbContext db, int clientId)
        {
            try
            {
                var clientScreenshot = db.ClientScreenshots.FirstOrDefault(cs => cs.ClientId == clientId);
                if (clientScreenshot == null || clientScreenshot.Screenshot == null)
                {
                    return (false, "Client screenshot not found", null);
                }
                return (true, "Client screenshot found", clientScreenshot.Screenshot);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"获取客户端截图失败: {ex.Message}");
                return (false, $"获取客户端截图失败: {ex.Message}", null);
            }
        }

        /// <summary>
        /// 删除客户端截图
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID</param>
        /// <returns>元组：(是否成功, 消息)</returns>
        public static (bool success, string message) DeleteClientScreenshot(ApplicationDbContext db, int clientId)
        {
            try
            {
                if (!db.Clients.Any(c => c.Id == clientId))
                {
                    return (false, "Client with specified ClientId does not exist");
                }

                var clientScreenshot = db.ClientScreenshots.FirstOrDefault(cs => cs.ClientId == clientId);
                if (clientScreenshot != null)
                {
                    db.ClientScreenshots.Remove(clientScreenshot);
                    db.SaveChanges();
                    return (true, $"Successfully deleted client screenshot for client {clientId}");
                }
                else
                {
                    return (false, "Client screenshot not found");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"删除客户端截图失败: {ex.Message}");
                return (false, $"删除客户端截图失败: {ex.Message}");
            }
        }
    }
}
