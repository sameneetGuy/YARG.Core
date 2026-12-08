
using System;
using System.IO;
using System.Linq;
using YARG.Core.Chart;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTDEChartLoader
    {
        public static SongChart Load(string songDirectory)
        {
            return Load(
                songDirectory,
                ParseSettings.Default_Midi);
        }

        public static SongChart Load(
            string songDirectory,
            ParseSettings parseSettings)
        {
            var data = ReadChartData(songDirectory);

            var tempoMap = new GHTempoMap(
                data.Fretbars);

            var midi = GHWTMidiConverter.Convert(
                tempoMap,
                data.GuitarExpertNotes,
                data.TimeSignatures,
                data.GuitarExpertStarPower,
                data.GuitarExpertTapping);

            return SongChart.FromMidi(
                in parseSettings,
                midi);
        }

        public static GHWTChartData ReadChartData(
            string songDirectory)
        {
            if (string.IsNullOrWhiteSpace(songDirectory))
            {
                throw new ArgumentException(
                    "Song directory is required.",
                    nameof(songDirectory));
            }

            if (!Directory.Exists(songDirectory))
            {
                throw new DirectoryNotFoundException(
                    songDirectory);
            }

            string iniPath = Path.Combine(
                songDirectory, "song.ini");

            var metadata = GHWTDEIniReader.Read(iniPath);

            if (metadata == null)
            {
                throw new InvalidDataException(
                    "Invalid WTDE song metadata.");
            }

            string contentPath = Path.Combine(
                songDirectory, "Content");

            string[] pakFiles = Directory.GetFiles(
                contentPath, "*_song.pak.xen");

            if (pakFiles.Length != 1)
            {
                throw new InvalidDataException(
                    "Expected exactly one WTDE song PAK.");
            }

            string pakPath = pakFiles[0];

            var entries = GHPakReader.ReadEntries(pakPath);

            uint songKey = GHQbKey.Compute(
                metadata.Checksum);

            var chartEntries = entries.Where(e =>
                e.Type == GHPakReader.TYPE_QB &&
                e.Name == songKey).ToArray();

            if (chartEntries.Length != 1)
            {
                throw new InvalidDataException(
                    "Expected exactly one WTDE chart QB.");
            }

            byte[] chartData = GHPakReader.ReadEntry(
                pakPath,
                chartEntries[0]);

            return GHWTChartReader.Read(
                chartData,
                metadata.Checksum);
        }
    }
}
