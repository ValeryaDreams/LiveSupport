using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Data.Entities;
using Server.Presence;
using System.Security.Claims;

namespace Server.Hubs
{
        [Authorize]
        public class SupportHub : Hub
        {
                private readonly PresenceTracker _presence;
                private readonly SupportDbContext _context;

                public SupportHub(PresenceTracker presence, SupportDbContext context)
                {
                        _presence = presence;
                        _context = context;
                }

                public override async Task OnConnectedAsync()
                {
                        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
                        var role = Context.User?.FindFirstValue(ClaimTypes.Role);

                        if (string.IsNullOrEmpty(userId))
                        {
                                await base.OnConnectedAsync();
                                return;
                        }

                        var becameOnline = _presence.UserConnected(userId, Context.ConnectionId);

                        if (role == "Agent")
                        {
                                await Groups.AddToGroupAsync(Context.ConnectionId, "Agents");
                        }

                        if (becameOnline)
                        {
                                await Clients.All.SendAsync("UserOnline", userId, role);
                        }

                        Console.WriteLine($"CONNECTED userId={userId}, role={role}, conn={Context.ConnectionId}");

                        await base.OnConnectedAsync();
                }

                // Сообщение конкретному пользователю.
                public Task NotifyUser(string userId, string mess)
                {
                        return Clients.User(userId).SendAsync("Receive", $"[to user {userId}] {mess}");
                }

                public override async Task OnDisconnectedAsync(Exception? exception)
                {
                        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
                        var role = Context.User?.FindFirstValue(ClaimTypes.Role);

                        if (!string.IsNullOrEmpty(userId))
                        {
                                var becameOffline = _presence.UserDisconnecting(userId, Context.ConnectionId);

                                if (becameOffline)
                                {
                                        await Clients.All.SendAsync("UserOffline", userId, role);
                                }
                        }

                        await base.OnDisconnectedAsync(exception);
                }

                public Task<List<string>> GetOnlineUser()
                {
                        return Task.FromResult(_presence.GetOnlineUsers().ToList());
                }

                public async Task SendToAll(string mess)
                {
                        Console.WriteLine($"Получено сообщение: {mess}");

                        // Receive - событие.
                        await Clients.All.SendAsync("Receive", mess);
                }

                public async Task JoinTicket(string ticketId)
                {
                        ticketId = ticketId.Trim();

                        var exist = await _context.Tickets.AnyAsync(t => t.Id == ticketId);
                        if (!exist)
                        {
                                _context.Tickets.Add(new Data.Entities.Ticket { Id = ticketId });
                                await _context.SaveChangesAsync();
                        }

                        // Добавление текущее соединение в группу.
                        await Groups.AddToGroupAsync(Context.ConnectionId, ticketId);

                        // Сообщение клиенту, что он добавлен в группу.
                        await Clients.Caller.SendAsync("System", $"Joined ticket: {ticketId}");
                }

                public async Task SendToTicket(string ticketId, string mess)
                {
                        ticketId = ticketId.Trim();
                        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Unknown";

                        var msg = new Message
                        {
                                TicketId = ticketId,
                                SenderUserId = userId,
                                Text = mess,
                                SentAt = DateTime.UtcNow,
                                Status = MessageStatus.Sent

                        };

                        _context.Add(msg);
                        await _context.SaveChangesAsync();

                        // Отправить сообщение всем участникам группы ticketId.
                        await Clients.Group(ticketId).SendAsync("ReceiveMessage", new {
                                id = msg.Id,
                                ticketId = msg.TicketId,
                                from = msg.SenderUserId,
                                text = msg.Text,
                                sentAt = msg.SentAt,
                                status = msg.Status.ToString()
                        });
                }

                public async Task<object> GetHistory(string ticketId, int page = 1, int size = 20)
                {
                        ticketId = ticketId.Trim();
                        page = Math.Max(page, 1);
                        size = Math.Clamp(size, 1, 100);

                        var query = _context.Messages
                                            .AsNoTracking()
                                            .Where(m => m.TicketId == ticketId)
                                            .OrderByDescending(m => m.SentAt);

                        var total = await query.CountAsync();

                        var items = await query.Skip((page - 1) * size)
                                               .Take(size)
                                               .Select(m => new
                                               {
                                                       id = m.Id,
                                                       ticketId = m.TicketId,
                                                       from = m.SenderUserId,
                                                       text = m.Text,
                                                       sentAt = m.SentAt,
                                                       status = m.Status.ToString()
                                               }).ToListAsync();

                        items.Reverse();

                        return new { total, page, size, items };
                }

                public async Task<List<object>> GetAfter(string ticketId, long afterId, int size = 100)
                {
                        ticketId=ticketId.Trim();
                        size = Math.Clamp(size, 1, 200);

                        var items = await _context.Messages
                                                  .AsNoTracking()
                                                  .Where(m => m.TicketId == ticketId && m.Id > afterId)
                                                  .OrderBy(m => m.Id)
                                                  .Take(size)
                                                  .Select(m => new
                                                  {
                                                          id = m.Id,
                                                          ticketId = m.TicketId,
                                                          from = m.SenderUserId,
                                                          text = m.Text,
                                                          sentAt = m.SentAt,
                                                          status = m.Status.ToString()
                                                  }).ToListAsync<object>();

                        return items;
                }

                public async Task Ack (long messageId, string status)
                {
                        var msg = await _context.Messages.FirstOrDefaultAsync(m => m.Id == messageId);

                        if(msg == null)
                        {
                                return;
                        }

                        if(Enum.TryParse<MessageStatus>(status, out var newStatus))
                        {
                                if(newStatus > msg.Status)
                                {
                                        msg.Status = newStatus;
                                        await _context.SaveChangesAsync();

                                        await Clients.Group(msg.TicketId).SendAsync("MessageStatusChanged", new
                                        {
                                                id = msg.Id,
                                                status = msg.Status.ToString()
                                        });
                                }
                        }
                }

        }
}