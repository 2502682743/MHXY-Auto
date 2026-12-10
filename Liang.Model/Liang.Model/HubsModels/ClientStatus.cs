using System.Text.Json.Serialization;

namespace Liang.Model
{
    public class ClientStatus
    {
        public long Id { get; set; }
        public int ClientId { get; set; }
        public string GameRegion { get; set; }
        public bool IsLuxuryClothing { get; set; }
        public string CurrentTask { get; set; }
        public int Status { get; set; } = 0; // 0:暂停,1:运行,2:关闭,3:未知 
        public string Screenshot { get; set; }
        public DateTime UploadedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        [JsonIgnore]
        public Client Client { get; set; }
    }
}
