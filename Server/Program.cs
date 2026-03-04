using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Server.Data;
using Server.Hubs;
using Server.Presence;
using Server.Services;
using System.Text;

namespace Server
{
        public class Program
        {
                public static void Main(string[] args)
                {
                        var builder = WebApplication.CreateBuilder(args);

                        var jwt = builder.Configuration.GetSection("Jwt");
                        var key = Encoding.UTF8.GetBytes(jwt["Key"]!);

                        var redisConn = builder.Configuration["Redis:ConnectionString"];
                        var prefix = builder.Configuration["Redis:ChannelPrefix"];

                        builder.Services.AddControllers();
                        builder.Services.AddEndpointsApiExplorer();
                        builder.Services.AddSwaggerGen();                       

                        builder.Services.AddSignalR()
                                        .AddStackExchangeRedis(redisConn, opt =>
                                        {
                                                opt.Configuration.ChannelPrefix = prefix;
                                        });

                        builder.Services
                                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                                .AddJwtBearer(opt =>
                                {
                                        opt.TokenValidationParameters = new TokenValidationParameters
                                        {
                                                ValidateIssuer = true,
                                                ValidateAudience = true,
                                                ValidateLifetime = true,
                                                ValidateIssuerSigningKey = true,
                                                ValidIssuer = jwt["Issuer"],
                                                ValidAudience = jwt["Audience"],
                                                IssuerSigningKey = new SymmetricSecurityKey(key)
                                        };

                                        opt.Events = new JwtBearerEvents
                                        {
                                                OnMessageReceived = context =>
                                                {
                                                        var accessToken = context.Request.Query["access_token"];
                                                        var path = context.HttpContext.Request.Path;

                                                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/support"))
                                                        {
                                                                context.Token = accessToken;
                                                        }

                                                        return Task.CompletedTask;
                                                }
                                        };
                                });

                        builder.Services.AddCors(opt =>
                        {
                                opt.AddDefaultPolicy(policy =>
                                {
                                        policy.WithOrigins("https://localhost:7183")
                                              .AllowAnyHeader()
                                              .AllowAnyMethod()
                                              .AllowCredentials();

                                });
                        });

                        builder.Services.AddAuthorization();

                        builder.Services.AddDbContext<SupportDbContext>(opt =>
                        opt.UseSqlite(builder.Configuration.GetConnectionString("SupportDb")));

                        builder.Services.AddSingleton<PresenceTracker>();
                        builder.Services.AddScoped<NotificationService>();

                        var app = builder.Build();

                        if (app.Environment.IsDevelopment())
                        {
                                app.UseSwagger();
                                app.UseSwaggerUI();
                        }

                        app.UseHttpsRedirection();

                        app.UseCors();

                        app.UseAuthentication();
                        app.UseAuthorization();
                        app.MapControllers();

                        // Регистрация маршрута на который будет подключаться клиент.
                        // по факту включает HUB как endpoint в ASP.NET pipeline.
                        app.MapHub<SupportHub>("/hubs/support");
                        app.MapHub<NotificationHub>("/hubs/notifications");

                        app.Run();
                }
        }
}