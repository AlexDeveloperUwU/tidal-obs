using Microsoft.AspNetCore.SignalR;

namespace TidalWidget.Hubs
{
    public class WidgetHub : Hub
    {
        public async Task SendMessage(string text)
        {
            await Clients.All.SendAsync("core:message", text);
        }
    }
}
