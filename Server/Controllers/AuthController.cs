using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Server.Controllers
{
        [ApiController]
        [Route("api/auth")]
        public class AuthController : ControllerBase
        {
                private readonly IConfiguration _config;

                public AuthController(IConfiguration config)
                {
                        _config = config;
                }

                public record LoginRequest(string UserId, string Role);

                [HttpPost("login")]
                public IActionResult Login([FromBody] LoginRequest req)
                {
                        if(req.Role is not ("Customer" or "Agent"))
                        {
                                return BadRequest("Role must be Customer or Agent");
                        }

                        var jwt = _config.GetSection("Jwt");
                        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
                        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

                        var claims = new List<Claim>
                        {
                                new(ClaimTypes.NameIdentifier, req.UserId), // UserIdentifier
                                new(ClaimTypes.Role, req.Role)
                        };

                        var token = new JwtSecurityToken(
                                issuer: jwt["Issuer"],
                                audience: jwt["Audience"],
                                claims: claims,
                                expires: DateTime.UtcNow.AddHours(2),
                                signingCredentials: creds
                        );

                        return Ok(new { access_token = new JwtSecurityTokenHandler().WriteToken(token) });
                }
        }
}
