using Microsoft.AspNetCore.SignalR;
using TidalWidget.Service;

namespace TidalWidget.Hubs
{
    /// <summary>
    /// This hub is the connection point for clients.
    /// It sends the current media state immediately upon connection.
    /// </summary>
    public class WidgetHub : Hub
    {
        private readonly MediaControlService _mediaService;

        public WidgetHub(MediaControlService mediaService)
        {
            _mediaService = mediaService;
        }

        /// <summary>
        /// Called when a new client connects to the hub.
        /// Sends the current known media state to that specific client.
        /// </summary>
        public override async Task OnConnectedAsync()
        {
            // Retrieve the last known state from the hosted service.
            var latestInfo = _mediaService.GetLatestMediaInfo();

            // Send the data only to the client that just connected.
            await Clients.Caller.SendAsync("UpdateMedia", latestInfo);

            await base.OnConnectedAsync();
        }
    }
}
