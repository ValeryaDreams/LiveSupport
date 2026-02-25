using Microsoft.AspNetCore.SignalR;

namespace Server.Hubs
{
        public class SupportHub: Hub
        {
                public async Task SendToAll(string mess)
                {
                        Console.WriteLine($"Получено сообщение: {mess}");

                        // Receive - событие.
                        await Clients.All.SendAsync("Receive", mess);
                }
        }
}
