using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace Server.Hubs
{
        [Authorize]
        public class NotificationHub : Hub
        {
                public override async Task OnConnectedAsync()
                {
                        var role = Context.User?.FindFirstValue(ClaimTypes.Role);

                        if (role == "Agent")
                        {
                                await Groups.AddToGroupAsync(Context.ConnectionId, "Agents");
                        }

                        await base.OnConnectedAsync();
                }
        }
}