namespace Liang.Model
{
    public class TaskStatusHeadPic
    {
        public int Id { get; set; }
        public int TaskStatusId { get; set; }
        public byte[] HeadPic { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        public TaskStatus TaskStatus { get; set; }
    }
}