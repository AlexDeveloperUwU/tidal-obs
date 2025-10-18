namespace TidalWidget.DTO
{
    public class MediaInfoDto
    {
        public string? SongTitle { get; set; }
        public string? SongSubtitle { get; set; }
        public string? SongArtist { get; set; }
        public byte[]? SongThumbnail { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsShuffleActive { get; set; }
        public string? AutoRepeatMode { get; set; }
    }
}
