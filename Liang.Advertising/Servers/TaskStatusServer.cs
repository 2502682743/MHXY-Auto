using Liang.Advertising.Data;
using Liang.Model;
using Microsoft.EntityFrameworkCore;
using TaskStatus = Liang.Model.TaskStatus;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 任务状态相关服务
    /// </summary>
    public static class TaskStatusServer
    {
        /// <summary>
        /// 获取任务状态列表（必须传入userId）
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="userId">用户ID（必填）</param>
        /// <returns>元组：(是否成功, 消息, 任务状态列表)</returns>
        public static (bool success, string message, List<TaskStatus> taskStatuses) GetTaskStatuses(ApplicationDbContext db, int userId)
        {
            try
            {
                if (!db.Users.Any(u => u.Id == userId))
                {
                    return (false, "User not found", new List<TaskStatus>());
                }

                var taskStatuses = db.TaskStatuses
                    .Where(ts => ts.Client.UserId == userId)
                    .Include(ts => ts.Client).ThenInclude(c => c.User).ToList();

                foreach (var ts in taskStatuses)
                {
                    ts.HeadPic = null;
                }

                return (true, "Task statuses retrieved successfully", taskStatuses);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"获取任务状态失败: {ex.Message}");
                return (false, $"获取任务状态失败: {ex.Message}", new List<TaskStatus>());
            }
        }

        /// <summary>
        /// 创建或更新任务状态
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="taskStatus">任务状态对象</param>
        /// <returns>元组：(是否成功, 消息, 任务状态对象, 是否为新建)</returns>
        public static (bool success, string message, TaskStatus? taskStatus, bool isCreated) CreateTaskStatus(ApplicationDbContext db, TaskStatus taskStatus)
        {
            try
            {
                if (taskStatus.HandleValue == -1)
                {
                    return (false, "Handle: 不可为负数", null, false);
                }

                if (!db.Clients.Any(c => c.Id == taskStatus.ClientId))
                {
                    return (false, "Client with specified ClientId does not exist", null, false);
                }

                var existingStatuses = db.TaskStatuses.Where(ts =>
                    ts.ClientId == taskStatus.ClientId &&
                    ts.Handle == new IntPtr(taskStatus.HandleValue)).ToList();

                if (existingStatuses.Count == 1)
                {
                    var existing = existingStatuses[0];
                    existing.Status = taskStatus.Status;
                    existing.Repair = taskStatus.Repair;
                    existing.Title = taskStatus.Title;
                    existing.Iscaptain = taskStatus.Iscaptain;
                    existing.IssetheadPic = taskStatus.IssetheadPic;
                    existing.HYZ = taskStatus.HYZ;
                    existing.GoldCoin = taskStatus.GoldCoin;
                    existing.SilverCoin = taskStatus.SilverCoin;
                    existing.UpdatedAt = DateTime.Now;
                    db.SaveChanges();
                    return (true, "Task status updated", existing, false);
                }
                else if (existingStatuses.Count > 1)
                {
                    var keepStatus = existingStatuses.OrderByDescending(ts => ts.Id).First();
                    var deleteStatuses = existingStatuses.Where(ts => ts.Id != keepStatus.Id).ToList();
                    var deleteIds = deleteStatuses.Select(ts => ts.Id).ToList();
                    var headPicsToDelete = db.TaskStatusHeadPics.Where(hp => deleteIds.Contains(hp.TaskStatusId)).ToList();
                    db.TaskStatusHeadPics.RemoveRange(headPicsToDelete);
                    db.TaskStatuses.RemoveRange(deleteStatuses);
                    keepStatus.Status = taskStatus.Status;
                    keepStatus.Repair = taskStatus.Repair;
                    keepStatus.Title = taskStatus.Title;
                    keepStatus.Iscaptain = taskStatus.Iscaptain;
                    keepStatus.IssetheadPic = taskStatus.IssetheadPic;
                    keepStatus.HYZ = taskStatus.HYZ;
                    keepStatus.GoldCoin = taskStatus.GoldCoin;
                    keepStatus.SilverCoin = taskStatus.SilverCoin;
                    keepStatus.UpdatedAt = DateTime.Now;
                    db.SaveChanges();
                    return (true, "Task status updated (duplicates removed)", keepStatus, false);
                }

                if (!string.IsNullOrWhiteSpace(taskStatus.HandleValue.ToString()))
                {
                    taskStatus.HeadPic = null;
                    taskStatus.CreatedAt = DateTime.Now;
                    taskStatus.UpdatedAt = DateTime.Now;
                    db.TaskStatuses.Add(taskStatus);
                    db.SaveChanges();
                    return (true, "Task status created", taskStatus, true);
                }
                else
                {
                    return (false, "创建任务状态失败: Handle为空", null, false);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"创建任务状态失败: {ex.Message}");
                return (false, $"创建任务状态失败: {ex.Message}", null, false);
            }
        }

        /// <summary>
        /// 删除指定客户端的所有任务状态及相关头像
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID</param>
        /// <returns>元组：(删除的任务状态数量, 删除的头像数量)</returns>
        public static (int taskStatusCount, int headPicCount) DeleteTaskStatusesByClientId(ApplicationDbContext db, int clientId)
        {
            var taskStatusIds = db.TaskStatuses.Where(ts => ts.ClientId == clientId).Select(ts => ts.Id).ToList();
            var headPicsToDelete = db.TaskStatusHeadPics.Where(tshp => taskStatusIds.Contains(tshp.TaskStatusId)).ToList();
            db.TaskStatusHeadPics.RemoveRange(headPicsToDelete);
            var taskStatusesToDelete = db.TaskStatuses.Where(ts => ts.ClientId == clientId).ToList();
            db.TaskStatuses.RemoveRange(taskStatusesToDelete);
            return (taskStatusesToDelete.Count, headPicsToDelete.Count);
        }
    }
}
