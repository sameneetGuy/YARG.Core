namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHWTDEMetadata
    {
        public string Checksum { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Year { get; set; } = string.Empty;
        public string Genre { get; set; } = string.Empty;
        public string Singer { get; set; } = string.Empty;
        public string GameCategory { get; set; } = string.Empty;
        public string ModAuthor { get; set; } = string.Empty;

        public bool IsOriginalArtist { get; set; }

        public float Volume { get; set; }
    }
}