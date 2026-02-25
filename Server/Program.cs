using Server.Hubs;

namespace Server
{
        public class Program
        {
                public static void Main(string[] args)
                {
                        var builder = WebApplication.CreateBuilder(args);

                        builder.Services.AddControllers();
                        builder.Services.AddEndpointsApiExplorer();
                        builder.Services.AddSwaggerGen();

                        builder.Services.AddSignalR();

                        var app = builder.Build();

                        if (app.Environment.IsDevelopment())
                        {
                                app.UseSwagger();
                                app.UseSwaggerUI();
                        }

                        app.UseHttpsRedirection();
                        app.UseAuthorization();
                        app.MapControllers();

                        // Регистрация маршрута на который будет подключаться клиент.
                        // по факту включает HUB как endpoint в ASP.NET pipeline.
                        app.MapHub<SupportHub>("/hubs/support");

                        app.Run();
                }
        }
}