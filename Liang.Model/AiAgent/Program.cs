using Liang.Model.AiAgent;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace AiAgent
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            // 创建服务容器
            var services = new ServiceCollection();
            
            // 注册AI Agent服务
            services.AddAiAgentService();
            
            // 构建服务提供者
            var serviceProvider = services.BuildServiceProvider();
            
            // 获取AI Agent服务
            var aiAgentService = serviceProvider.GetRequiredService<IAiAgentService>();
            
            // 初始化AI Agent
            aiAgentService.Initialize(false);
            
            Console.WriteLine("=== C# AI Agent 已启动 ===");
            Console.WriteLine("输入 'exit' 退出程序");
            
            // 开始对话循环
            while (true)
            {
                Console.Write("你：");
                var input = Console.ReadLine();
                
                if (input?.ToLower() == "exit")
                {
                    Console.WriteLine("=== 程序已退出 ===");
                    break;
                }
                
                if (!string.IsNullOrEmpty(input))
                {
                    try
                    {
                        // 调用AI对话
                        var response = await aiAgentService.ChatAsync(input, default);
                        Console.WriteLine($"AI：{response}\n");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"\n【错误】{ex.Message}\n");
                    }
                }
            }
        }
    }
}
