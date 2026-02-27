using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Server.Presence;
using System.Security.Claims;

namespace Server.Hubs
{
        [Authorize]
        public class SupportHub: Hub
        {
                private readonly PresenceTracker _presence;

                public SupportHub(PresenceTracker presence)
                {
                        _presence = presence;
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

                // Сообщение конкретному пользавателю.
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
                        // Добавление текущее соединение в группу.
                        await Groups.AddToGroupAsync(Context.ConnectionId, ticketId);

                        // Сообщение клиенту, что он добавлен в группу.
                        await Clients.Caller.SendAsync("System", $"Joined ticket: {ticketId}");
                }

                public async Task SendToTicket(string ticketId, string mess)
                {
                        // Отправить сообщение всем участникам группы ticketId.
                        await Clients.Group(ticketId).SendAsync("Receive", $"[{ticketId}] {mess}");
                }
        }
}
