using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using TidalWidget.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Add the SignalR services to the web application.
builder.Services.AddSignalR();

// Add CORS policy for development (localhost & file://)
builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "AllowLocalDev",
        policy =>
        {
            policy
                .WithOrigins("http://localhost", "null")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    );
});

var app = builder.Build();

// Use the defined CORS policy BEFORE mapping the hub.
app.UseCors("AllowLocalDev");

// Map the hubs to the web application.
app.MapHub<WidgetHub>("/widget");

// Run the server
app.Run();
