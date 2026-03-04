using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Services;
using System.Security.Claims;

namespace Server.Controllers
{
        [ApiController]
        [Route("api/tickets")]
        [Authorize]
        public class TicketsController : ControllerBase
        {
                private readonly SupportDbContext _context;
                private readonly NotificationService _notify;

                public TicketsController(SupportDbContext context, NotificationService notify)
                {
                        _context = context;
                        _notify = notify;
                }

                [HttpPost("{ticketId}/create")]
                public async Task<IActionResult> Create(string ticketId)
                {
                        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                        var role = User.FindFirstValue(ClaimTypes.Role);

                        var exists = await _context.Tickets.AnyAsync(t => t.Id == ticketId);
                        if (!exists)
                        {
                                _context.Tickets.Add(new() { Id = ticketId });
                                await _context.SaveChangesAsync();

                                await _notify.NewTicketCreated(ticketId, userId);
                        }

                        return Ok();
                }

                [Authorize(Roles ="Agent")]
                [HttpPost("{ticketId}/assign/{agentId}")]
                public async Task<IActionResult> Assign(string ticketId, string agentId)
                {
                        await _notify.TicketAssigned(ticketId, agentId);
                        return Ok();
                }

                [Authorize(Roles ="Agent")]
                [HttpPost("{ticketId}/close/{customerId}")]
                public async Task<IActionResult> Close(string ticketId, string customerId)
                {
                        await _notify.TicketClosed(ticketId, customerId);
                        return Ok();
                }
        }
}
