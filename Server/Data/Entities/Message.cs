using Microsoft.AspNetCore.Authentication;

namespace Server.Data.Entities
{
        public enum MessageStatus
        {
                Sent,
                Delivered,
                Read
        }

        public class Message
        {
                public long Id { get; set; }

                public string TicketId { get; set; } = default!;
                public Ticket Ticket { get; set; } = default!;

                public string SenderUserId { get; set; } = default!;
                public string Text { get; set; } = default!;
                public DateTime SentAt { get; set; } = DateTime.UtcNow;

                public MessageStatus Status { get; set; } = default!;
        }
}
