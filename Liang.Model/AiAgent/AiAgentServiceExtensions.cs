using Microsoft.Extensions.DependencyInjection;

namespace Liang.Model.AiAgent
{
    public static class AiAgentServiceExtensions
    {
        public static IServiceCollection AddAiAgentService(this IServiceCollection services)
        {
            services.AddSingleton<IAiAgentService, AiAgentService>();
            return services;
        }
    }
}
