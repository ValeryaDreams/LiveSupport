namespace Server.Data.Entities
{
        public class Ticket
        {
                public string Id { get; set; } = default!;
                public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

                public List<Message> Messages { get; set; } = new();
        }
}
