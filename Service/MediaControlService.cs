using Microsoft.AspNetCore.SignalR;
using TidalWidget.DTO;
using TidalWidget.Hubs;
using TidalWidget.Utils;
using Windows.Media.Control;

namespace TidalWidget.Service
{
    /// <summary>
    /// A background service that monitors the Windows Media Controls for the Tidal desktop app.
    /// It broadcasts media state changes (song, artist, playback status) to clients via SignalR.
    /// </summary>
    public class MediaControlService : IHostedService, IDisposable
    {
        // Injected SignalR hub context to send messages to clients.
        private readonly IHubContext<WidgetHub> _hubContext;

        // Injected logger for logging information and errors.
        private readonly ILogger<MediaControlService> _logger;

        // Source for managing the service's lifetime cancellation.
        private readonly CancellationTokenSource _cancellationTokenSource;

        // Manages media sessions across the entire system (e.g., Tidal, Spotify).
        private GlobalSystemMediaTransportControlsSessionManager _manager;

        // The specific media session for the Tidal desktop app.
        private GlobalSystemMediaTransportControlsSession? _tidalSession;

        // The App ID for the Tidal desktop application. Used to identify its session.
        private const string TidalAppId = "com.squirrel.TIDAL.TIDAL";

        // Field to store the last known media state, accessible by the Hub.
        private MediaInfoDto? _latestMediaInfo;

        /// <summary>
        /// Retrieves the last known media information state.
        /// </summary>
        public MediaInfoDto? GetLatestMediaInfo() => _latestMediaInfo;

        /// <summary>
        /// Initializes a new instance of the <see cref="MediaControlService"/>.
        /// </summary>
        /// <param name="hubContext">The injected SignalR hub context.</param>
        public MediaControlService(
            IHubContext<WidgetHub> hubContext,
            ILogger<MediaControlService> logger
        )
        {
            _hubContext = hubContext;
            _logger = logger;
            _cancellationTokenSource = new CancellationTokenSource();
        }

        /// <summary>
        /// Called when the service is started. Begins monitoring for media sessions.
        /// </summary>
        /// <param name="cancellationToken">A token to observe for cancellation requests.</param>
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("MediaControlService started. Searching for Tidal sessions.");

            // Request access to the system's media session manager.
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            // Subscribe to session changes (e.g., when an app like Tidal starts or stops).
            _manager.SessionsChanged += Manager_SessionsChanged;

            // Run an initial check in case Tidal is already running.
            CheckForTidalSession();
        }

        /// <summary>
        /// Handles the system's SessionsChanged event, which fires when media apps open or close.
        /// </summary>
        private void Manager_SessionsChanged(
            GlobalSystemMediaTransportControlsSessionManager sender,
            SessionsChangedEventArgs args
        )
        {
            _logger.LogDebug("System media sessions changed.");
            // When sessions change, check again for the Tidal session.
            CheckForTidalSession();
        }

        /// <summary>
        /// Finds the Tidal media session and subscribes or unsubscribes to its events accordingly.
        /// </summary>
        private void CheckForTidalSession()
        {
            // Find the current Tidal session by its App ID.
            var newTidalSession = _manager
                .GetSessions()
                .FirstOrDefault(session => session.SourceAppUserModelId == TidalAppId);

            // If the session hasn't changed, do nothing.
            if (newTidalSession == _tidalSession)
            {
                return;
            }

            // --- Unsubscribe from Old Session ---
            if (_tidalSession != null)
            {
                _logger.LogInformation(
                    "Tidal session closed or changed. Unsubscribing from events."
                );
                _tidalSession.MediaPropertiesChanged -= TidalSession_MediaPropertiesChanged;
                _tidalSession.PlaybackInfoChanged -= TidalSession_PlaybackInfoChanged;
            }

            // Store the new session (could be null if Tidal was closed).
            _tidalSession = newTidalSession;

            // --- Subscribe to New Session ---
            if (_tidalSession != null)
            {
                _logger.LogInformation("Tidal session found/opened. Subscribing to events.");
                _tidalSession.MediaPropertiesChanged += TidalSession_MediaPropertiesChanged;
                _tidalSession.PlaybackInfoChanged += TidalSession_PlaybackInfoChanged;

                // Send an initial full update with the current song info.
                // This updates _latestMediaInfo and broadcasts to existing clients.
                _ = SendFullMediaUpdateAsync();
            }
            else
            {
                _logger.LogInformation("Tidal session is currently unavailable.");

                // If no session was found (Tidal closed), clear the stored state and notify clients.
                _latestMediaInfo = null;
                _hubContext.Clients.All.SendAsync("UpdateMedia", null);
            }
        }

        /// <summary>
        /// Handles the MediaPropertiesChanged event from the Tidal session (e.g., song change).
        /// </summary>
        private async void TidalSession_MediaPropertiesChanged(
            GlobalSystemMediaTransportControlsSession sender,
            MediaPropertiesChangedEventArgs args
        )
        {
            _logger.LogInformation(
                "MediaPropertiesChanged (New Song/Metadata). Sending full update."
            );

            // A song change requires a full update with all metadata.
            await SendFullMediaUpdateAsync();
        }

        /// <summary>
        /// Handles the PlaybackInfoChanged event from the Tidal session (e.g., play/pause).
        /// </summary>
        private async void TidalSession_PlaybackInfoChanged(
            GlobalSystemMediaTransportControlsSession sender,
            PlaybackInfoChangedEventArgs args
        )
        {
            var playbackInfo = sender.GetPlaybackInfo();
            var status = playbackInfo?.PlaybackStatus.ToString() ?? "Unknown";

            _logger.LogInformation(
                "PlaybackInfoChanged (Status: {Status}). Sending full update.",
                status
            );

            // A change in playback status (play, pause, shuffle, repeat) also requires a full update.
            await SendFullMediaUpdateAsync();
        }

        /// <summary>
        /// Gathers all media information (metadata, playback state) and sends it to clients.
        /// </summary>
        private async Task SendFullMediaUpdateAsync()
        {
            if (_tidalSession == null)
            {
                _logger.LogError("Attempted to send full update but _tidalSession was null.");
                return;
            }

            // Get media properties like title and artist.
            var mediaProperties = await _tidalSession.TryGetMediaPropertiesAsync();

            // Get playback info like the current status (playing, paused).
            var playbackInfo = _tidalSession.GetPlaybackInfo();

            if (mediaProperties == null || playbackInfo == null)
            {
                _logger.LogWarning("Failed to retrieve essential media properties for Tidal.");

                // Clear state on error
                _latestMediaInfo = null;
                await _hubContext.Clients.All.SendAsync("UpdateMedia", null);
                return;
            }

            _logger.LogDebug(
                "Full Update Sent: {Title} by {Artist}. Status: {Status}",
                mediaProperties.Title,
                mediaProperties.Artist,
                playbackInfo.PlaybackStatus
            );

            // Create our fully-typed DTO with all the data.
            var mediaInfo = new MediaInfoDto
            {
                SongTitle = mediaProperties.Title,
                SongArtist = mediaProperties.Artist,
                SongSubtitle = mediaProperties.Subtitle,
                IsPlaying =
                    playbackInfo.PlaybackStatus
                    == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                SongThumbnail = await ThumbnailConverter.GetBytesFromReferenceAsync(
                    mediaProperties.Thumbnail
                ),
                IsShuffleActive = playbackInfo.IsShuffleActive ?? false,
                AutoRepeatMode = playbackInfo.AutoRepeatMode?.ToString() ?? "None",
            };

            // Store the latest state before sending. This is crucial for new connections.
            _latestMediaInfo = mediaInfo;

            // Send the complete DTO to all connected clients using the "UpdateMedia" message.
            await _hubContext.Clients.All.SendAsync("UpdateMedia", mediaInfo);
        }

        /// <summary>
        /// Called when the service is stopping. Cleans up event subscriptions and resources.
        /// </summary>
        /// <param name="cancellationToken">A token to observe for cancellation requests.</param>
        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("MediaControlService stopping.");

            // Unsubscribe from events to prevent memory leaks on shutdown.
            if (_manager != null)
            {
                _manager.SessionsChanged -= Manager_SessionsChanged;
            }
            if (_tidalSession != null)
            {
                _tidalSession.MediaPropertiesChanged -= TidalSession_MediaPropertiesChanged;
                _tidalSession.PlaybackInfoChanged -= TidalSession_PlaybackInfoChanged;
            }

            _cancellationTokenSource.Cancel();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Disposes of managed resources used by the service.
        /// </summary>
        public void Dispose()
        {
            // Dispose of the CancellationTokenSource.
            _cancellationTokenSource.Dispose();
        }
    }
}
