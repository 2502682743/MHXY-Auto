using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Liang.Common;

namespace Liang.Advertising.Services
{
    public class ErrorHandler
    {
        private readonly RequestDelegate _next;

        public ErrorHandler(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                // 处理错误
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            // 记录错误到控制台
            Console.WriteLine($"ErrorHandler caught exception: {exception.Message}");
            Console.WriteLine($"Stack trace: {exception.StackTrace}");
            
            // 记录错误
            var errorMessage = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{exception.ToString()}\n\n";
            
            // 保存到本地文件
            SaveErrorToFile(errorMessage);
            
            // 发送邮件
            SendErrorEmail(errorMessage);
            
            // 返回错误响应
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Internal Server Error");
        }

        private void SaveErrorToFile(string errorMessage)
        {
            try
            {
                // 确保错误日志目录存在
                var errorLogDir = Path.Combine(AppContext.BaseDirectory, "ErrorLogs");
                if (!Directory.Exists(errorLogDir))
                {
                    Directory.CreateDirectory(errorLogDir);
                }
                
                // 保存错误日志到文件
                var errorLogFile = Path.Combine(errorLogDir, $"error_{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(errorLogFile, errorMessage);
            }
            catch (Exception)
            {
                // 忽略文件保存错误，避免级联错误
            }
        }

        private void SendErrorEmail(string errorMessage)
        {
            try
            {
                // 创建邮件消息
                var mailMessage = new System.Net.Mail.MailMessage();
                mailMessage.Subject = $"[Liang.Advertising] 错误报告 - {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
                mailMessage.Body = errorMessage;
                mailMessage.IsBodyHtml = false;
                
                // 发送邮件（收件邮箱请替换为自己的地址）
                QQMail.Instance.SendMail("your-recipient@example.com", mailMessage);
            }
            catch (Exception)
            {
                // 忽略邮件发送错误，避免级联错误
            }
        }
    }

    public static class ErrorHandlerExtensions
    {
        public static IApplicationBuilder UseErrorHandler(this IApplicationBuilder builder)
        {
            return builder.UseMiddleware<ErrorHandler>();
        }
    }
}