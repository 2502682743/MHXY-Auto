using System.Text.Json.Serialization;

namespace Liang.Model
{
    public class Client
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string ClientName { get; set; }
        public string ClientId { get; set; }
        public bool IsActive { get; set; } 
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        [JsonIgnore]
        public User User { get; set; }
        [JsonIgnore]
        public ICollection<ClientStatus> ClientStatuses { get; set; }
        [JsonIgnore]
        public ICollection<TaskStatus> TaskStatuses { get; set; }
        [JsonIgnore]
        public ICollection<ClientCcreenshot> ClientScreenshots { get; set; }
    }
}
