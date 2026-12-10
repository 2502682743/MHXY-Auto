using Liang.Advertising.Data;
using Liang.Model;
using Microsoft.EntityFrameworkCore;
using TaskStatus = Liang.Model.TaskStatus;

namespace Liang.Advertising.Servers
{
    /// <summary>
    /// 头像相关服务
    /// </summary>
    public static class HeadPicServer
    {
        /// <summary>
        /// 上传头像并创建或更新任务状态
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID</param>
        /// <param name="handle">窗口句柄</param>
        /// <param name="name">角色名称</param>
        /// <param name="title">称号</param>
        /// <param name="status">状态</param>
        /// <param name="repair">修理</param>
        /// <param name="iscaptain">是否队长</param>
        /// <param name="issetheadPic">是否设置头像</param>
        /// <param name="hyz">会员等级</param>
        /// <param name="goldCoin">金币</param>
        /// <param name="silverCoin">银币</param>
        /// <param name="headPicBytes">头像字节数组</param>
        /// <returns>元组：(是否成功, 消息, 任务状态对象)</returns>
        public static (bool success, string message, TaskStatus? taskStatus) UploadHeadPic(
            ApplicationDbContext db,
            int clientId,
            string handle,
            string name,
            string title,
            bool? status,
            bool? repair,
            bool? iscaptain,
            bool? issetheadPic,
            decimal? hyz,
            decimal? goldCoin,
            decimal? silverCoin,
            byte[] headPicBytes)
        {
            try
            {
                if (!db.Clients.Any(c => c.Id == clientId))
                {
                    return (false, "Client with specified ClientId does not exist", null);
                }

                var taskStatus = db.TaskStatuses.FirstOrDefault(ts => ts.ClientId == clientId && ts.Handle == nint.Parse(handle) && ts.Name == name);
                if (taskStatus != null)
                {
                    taskStatus.Status = status ?? taskStatus.Status;
                    taskStatus.Repair = repair ?? taskStatus.Repair;
                    taskStatus.Name = !string.IsNullOrEmpty(name) ? name : taskStatus.Name;
                    taskStatus.Title = !string.IsNullOrEmpty(title) ? title : taskStatus.Title;
                    taskStatus.Iscaptain = iscaptain ?? taskStatus.Iscaptain;
                    taskStatus.IssetheadPic = issetheadPic ?? taskStatus.IssetheadPic;
                    taskStatus.HYZ = hyz ?? taskStatus.HYZ;
                    taskStatus.GoldCoin = goldCoin ?? taskStatus.GoldCoin;
                    taskStatus.SilverCoin = silverCoin ?? taskStatus.SilverCoin;
                    taskStatus.UpdatedAt = DateTime.Now;
                    Console.WriteLine($"Updating existing task status: {taskStatus.Id}");
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(handle))
                    {
                        taskStatus = new TaskStatus
                        {
                            ClientId = clientId,
                            Handle = nint.Parse(handle),
                            Status = status,
                            Repair = repair,
                            Name = name,
                            Title = title,
                            Iscaptain = iscaptain,
                            IssetheadPic = issetheadPic,
                            HYZ = hyz,
                            GoldCoin = goldCoin,
                            SilverCoin = silverCoin,
                            HeadPic = null,
                            CreatedAt = DateTime.Now,
                            UpdatedAt = DateTime.Now
                        };
                        db.TaskStatuses.Add(taskStatus);
                        Console.WriteLine("Creating new task status");
                    }
                }

                db.SaveChanges();
                Console.WriteLine("TaskStatus SaveChanges completed successfully");

                if (taskStatus == null)
                {
                    return (false, "Failed to create task status", null);
                }

                var existingHeadPic = db.TaskStatusHeadPics.FirstOrDefault(tshp => tshp.TaskStatusId == taskStatus.Id);
                if (existingHeadPic != null)
                {
                    existingHeadPic.HeadPic = headPicBytes;
                    existingHeadPic.UpdatedAt = DateTime.Now;
                    db.SaveChanges();
                    Console.WriteLine($"Updating existing head pic for task status {taskStatus.Id}");
                }
                else
                {
                    var newHeadPic = new TaskStatusHeadPic
                    {
                        TaskStatusId = taskStatus.Id,
                        HeadPic = headPicBytes,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };
                    db.TaskStatusHeadPics.Add(newHeadPic);
                    db.SaveChanges();
                    Console.WriteLine($"Creating new head pic for task status {taskStatus.Id}");
                }

                Console.WriteLine("TaskStatusHeadPic SaveChanges completed successfully");
                return (true, "Head pic uploaded successfully", taskStatus);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing file or saving to database: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return (false, $"Error processing file or saving to database: {ex.Message}", null);
            }
        }

        /// <summary>
        /// 获取头像
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="clientId">客户端ID</param>
        /// <param name="name">角色名称或句柄</param>
        /// <returns>元组：(是否成功, 消息, 头像字节数组)</returns>
        public static (bool success, string message, byte[]? headPic) GetHeadPic(ApplicationDbContext db, int clientId, string name)
        {
            try
            {
                var taskStatus = db.TaskStatuses.FirstOrDefault(ts => ts.ClientId == clientId && ts.Name == name);

                if (taskStatus == null)
                {
                    try
                    {
                        nint handle = nint.Parse(name);
                        taskStatus = db.TaskStatuses.FirstOrDefault(ts => ts.ClientId == clientId && ts.Handle == handle);
                    }
                    catch { }
                }

                if (taskStatus == null)
                {
                    return (false, "Task status not found", null);
                }

                var headPicRecord = db.TaskStatusHeadPics.FirstOrDefault(tshp => tshp.TaskStatusId == taskStatus.Id);
                if (headPicRecord != null && headPicRecord.HeadPic != null)
                {
                    return (true, "Head pic found", headPicRecord.HeadPic);
                }

                return (false, "Head pic not found", null);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"获取头像失败: {ex.Message}");
                return (false, $"获取头像失败: {ex.Message}", null);
            }
        }

        /// <summary>
        /// 获取头像记录列表（必须传入userId）
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="userId">用户ID（必填）</param>
        /// <returns>元组：(是否成功, 消息, 头像记录列表)</returns>
        public static (bool success, string message, List<TaskStatusHeadPic> headPics) GetTaskStatusHeadPics(ApplicationDbContext db, int userId)
        {
            try
            {
                if (!db.Users.Any(u => u.Id == userId))
                {
                    return (false, "User not found", new List<TaskStatusHeadPic>());
                }

                var headPics = db.TaskStatusHeadPics
                    .Include(tshp => tshp.TaskStatus).ThenInclude(ts => ts.Client)
                    .Where(tshp => tshp.TaskStatus.Client.UserId == userId).ToList();

                foreach (var hp in headPics)
                {
                    hp.HeadPic = null;
                }

                return (true, "Head pics retrieved successfully", headPics);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"获取头像记录失败: {ex.Message}");
                return (false, $"获取头像记录失败: {ex.Message}", new List<TaskStatusHeadPic>());
            }
        }

        /// <summary>
        /// 删除头像记录
        /// </summary>
        /// <param name="db">数据库上下文</param>
        /// <param name="taskStatusId">任务状态ID</param>
        /// <returns>元组：(是否成功, 消息)</returns>
        public static (bool success, string message) DeleteTaskStatusHeadPic(ApplicationDbContext db, int taskStatusId)
        {
            try
            {
                var headPicRecord = db.TaskStatusHeadPics.FirstOrDefault(tshp => tshp.TaskStatusId == taskStatusId);
                if (headPicRecord == null)
                {
                    return (false, "Head pic not found");
                }

                db.TaskStatusHeadPics.Remove(headPicRecord);
                db.SaveChanges();
                return (true, $"Successfully deleted head pic for task status {taskStatusId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"删除头像失败: {ex.Message}");
                return (false, $"删除头像失败: {ex.Message}");
            }
        }
    }
}
