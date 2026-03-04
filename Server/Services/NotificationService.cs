using Microsoft.AspNetCore.SignalR;
using Server.Hubs;

namespace Server.Services
{
        public class NotificationService
        {
                private readonly IHubContext<NotificationHub> _hub;

                public NotificationService(IHubContext<NotificationHub> hub)
                {
                        this._hub = hub;
                }

                public Task NewTicketCreated(string ticketId, string customerId)
                {
                        return _hub.Clients.Group("Agents").SendAsync("NewTicketCreated", new
                        {
                                ticketId,
                                customerId
                        });
                }

                public Task TicketAssigned(string ticketId, string agentId)
                {
                        return _hub.Clients.User(agentId).SendAsync("TicketAssigned", new
                        {
                                ticketId,
                                agentId
                        });
                }

                public Task TicketClosed(string ticketId, string customerId)
                {
                        return _hub.Clients.User(customerId).SendAsync("TicketClosed", new
                        {
                                ticketId,
                                customerId
                        });
                }
        }
}
