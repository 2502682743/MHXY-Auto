namespace Liang.Model
{
    public class CreateUserClientRequest
    {
        public User User { get; set; }
        public Client Client { get; set; }
        public ClientStatus ClientStatus { get; set; }
    }

    public class SendCommandRequest
    {
        public string ClientId { get; set; }
        public string Command { get; set; }
    }

    public class UpdateTaskQueueRequest
    {
        public string ClientId { get; set; }
        public string TaskQueueJson { get; set; }
    }
}
