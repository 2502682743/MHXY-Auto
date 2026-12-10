using System.Text.Json.Serialization;

namespace Liang.Model
{
    public class ClientCcreenshot
    {
        public int Id { get; set; }
        public int ClientId { get; set; }
        public byte[]? Screenshot { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        [JsonIgnore]
        public Client Client { get; set; }
    }
}