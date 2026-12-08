#nullable enable

using System;
using System.IO;
using System.Globalization;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YARG.Core.IO;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.Song
{
    public sealed class GHWTDEEntry : SongEntry
    {
        private readonly string _directory;
        private readonly DateTime _chartLastWrite;

        public override EntryType SubType =>
            EntryType.GHWTDE;

        public override string SortBasedLocation =>
            _directory;

        public override string ActualLocation =>
            _directory;

        public override DateTime GetLastWriteTime() =>
            _chartLastWrite;

        private GHWTDEEntry(
            string directory,
            DateTime chartLastWrite)
        {
            _directory = directory;
            _chartLastWrite = chartLastWrite;
            _lastModifiedTime = chartLastWrite;
        }

        public static GHWTDEEntry Create(
            string songDirectory)
        {
            string directory =
                Path.GetFullPath(songDirectory);

            string iniPath =
                Path.Combine(directory, "song.ini");

            var metadata =
                GHWTDEIniReader.Read(iniPath);

            if (metadata == null)
            {
                throw new InvalidDataException(
                    "Invalid WTDE song metadata.");
            }

            string[] pakFiles = Directory.GetFiles(
                Path.Combine(directory, "Content"),
                "*_song.pak.xen");

            if (pakFiles.Length != 1)
            {
                throw new InvalidDataException(
                    "Expected exactly one WTDE song PAK.");
            }

            string pakPath = pakFiles[0];

            var chartData =
                GHWTDEChartLoader.ReadChartData(directory);

            if (chartData.GuitarExpertNotes.Length == 0)
            {
                throw new InvalidDataException(
                    "No Expert guitar notes found.");
            }

            double duration =
				GHWTDEAudioLoader.GetDuration(directory);

            var entry = new GHWTDEEntry(
                directory,
                File.GetLastWriteTime(pakPath));

            entry._metadata.Name = metadata.Title;
            entry._metadata.Artist = metadata.Artist;
            entry._metadata.Genre = metadata.Genre;
            entry._metadata.Year = metadata.Year;
            entry._metadata.Source = "ghwtde";
            entry._metadata.Playlist = "Guitar Hero WTDE";
            entry._metadata.IsMaster =
                metadata.IsOriginalArtist;

            entry._metadata.SongLength = (long)Math.Round(
                duration * 1000.0);

            entry._metadata.SongOffset = 0;

            entry._parsedYear = metadata.Year;

            if (int.TryParse(
                metadata.Year,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int year))
            {
                entry._yearAsNumber = year;
            }

            entry._parts.FiveFretGuitar
                .ActivateDifficulty(Difficulty.Expert);

            entry._parts.FiveFretGuitar.Intensity = 0;

            // Hash the original chart payload.
            var entries = GHPakReader.ReadEntries(pakPath);

            var chartEntry =
                GHWTDEChartLocator.FindChartEntry(
                    pakPath,
                    entries,
                    metadata.Checksum);

            byte[] chartBytes =
                GHPakReader.ReadEntry(pakPath, chartEntry);

            entry._hash = HashWrapper.Hash(chartBytes);

            entry.SetSortStrings();

            return entry;
        }

        public override SongChart? LoadChart()
        {
            return GHWTDEChartLoader.Load(_directory);
        }

        public override StemMixer? LoadAudio(
            float speed,
            double volume,
            bool enableCensoring,
            params SongStem[] ignoreStems)
        {
            return GHWTDEAudioLoader.LoadAudio(
                _directory,
                speed,
                volume,
                ignoreStems);
        }

        public override StemMixer? LoadPreviewAudio(
            float speed,
            bool enableCensoring)
        {
            return GHWTDEAudioLoader.LoadPreviewAudio(
                _directory,
                speed);
        }

        public override YARGImage? LoadAlbumData()
        {
            return null;
        }

        public override BackgroundResult? LoadBackground(
            bool enableCensoring,
            bool excludeYarground = false)
        {
            return null;
        }

        public override FixedArray<byte>? LoadMiloData()
        {
            return null;
        }

        public override FixedArray<byte>? LoadVocData()
        {
            return null;
        }
    }
}
