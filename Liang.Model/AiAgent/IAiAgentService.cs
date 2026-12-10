using System.Threading.Tasks;

namespace Liang.Model.AiAgent
{
    public interface IAiAgentService
    {
        // 初始化方法
        void Initialize(bool IsWpf);

        // 对话入口方法
        Task<string> ChatAsync(string message, System.Threading.CancellationToken cancellationToken = default);
    }
}
