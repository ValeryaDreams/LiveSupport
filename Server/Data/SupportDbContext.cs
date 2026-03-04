using Microsoft.EntityFrameworkCore;
using Server.Data.Entities;

namespace Server.Data
{
        public class SupportDbContext: DbContext
        {
                public DbSet<Ticket> Tickets => Set<Ticket>();
                public DbSet<Message> Messages => Set<Message>();

                public SupportDbContext(DbContextOptions options) : base(options)
                {

                }

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                        modelBuilder.Entity<Ticket>().HasKey(t => t.Id);
                        modelBuilder.Entity<Message>().HasKey(m => m.Id);

                        modelBuilder.Entity<Message>().HasOne(m => m.Ticket)
                                                      .WithMany(m => m.Messages)
                                                      .HasForeignKey(m => m.TicketId);

                        modelBuilder.Entity<Message>()
                                .HasIndex(m => new { m.TicketId, m.SentAt });
                }
        }
}
