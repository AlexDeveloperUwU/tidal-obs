using TidalWidget.Hubs;
using TidalWidget.Service;

var builder = WebApplication.CreateBuilder(args);

// Add the SignalR services to the web application.
builder.Services.AddSignalR();

// Register MediaControlService as a Singleton so its single instance
// (which holds the current state) can be injected into the SignalR Hub.
builder.Services.AddSingleton<MediaControlService>();

// Register our MediaControlService to run in the background, using the Singleton instance.
builder.Services.AddHostedService(provider => provider.GetRequiredService<MediaControlService>());

// Add CORS policy for development (localhost & file://)
builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "AllowLocalDev",
        policy =>
        {
            policy
                .WithOrigins("http://localhost", "null", "https://codi.link")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    );
});

var app = builder.Build();

// Use the defined CORS policy BEFORE mapping the hub.
app.UseCors("AllowLocalDev");

// Use the default folder for the assets.
app.UseDefaultFiles();

// Enable the map for the default static files (wwwroot).
app.UseStaticFiles();

// Map the hubs to the web application.
app.MapHub<WidgetHub>("/widget");

// Run the server
app.Run();