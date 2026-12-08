
using System;
using System.Collections.Generic;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTChartReader
    {
        public static GHWTChartData Read(
            byte[] chartData,
            string checksum)
        {
            if (chartData == null)
            {
                throw new ArgumentNullException(
                    nameof(chartData));
            }

            if (string.IsNullOrWhiteSpace(checksum))
            {
                throw new ArgumentException(
                    "Song checksum is required.",
                    nameof(checksum));
            }

            var qb = new GHQbReader(chartData);

            var sections = qb.BuildSectionIndex();

            int[] fretbars = qb.ReadIntegerArray(
                GetRequiredSection(
                    sections,
                    $"{checksum}_fretbars"));

            int[][] timeSignatures =
                qb.ReadIntegerArrayArray(
                    GetRequiredSection(
                        sections,
                        $"{checksum}_timesig"));

            int[] noteValues = qb.ReadIntegerArray(
                GetRequiredSection(
                    sections,
                    $"{checksum}_song_expert"));

            var notes = GHWTNoteReader.Read(noteValues);

            int[][] starPower = ReadOptionalPhrases(
                qb,
                sections,
                $"{checksum}_expert_star");

            int[][] tapping = ReadOptionalPhrases(
                qb,
                sections,
                $"{checksum}_expert_tapping");

            return new GHWTChartData(
                fretbars,
                timeSignatures,
                notes,
                starPower,
                tapping);
        }

        private static int GetRequiredSection(
            IReadOnlyDictionary<uint, int> sections,
            string name)
        {
            uint key = GHQbKey.Compute(name);

            if (!sections.TryGetValue(key, out int offset))
            {
                throw new InvalidDataException(
                    $"Required QB section not found: {name}");
            }

            return offset;
        }

        private static int[][] ReadOptionalPhrases(
            GHQbReader qb,
            IReadOnlyDictionary<uint, int> sections,
            string name)
        {
            uint key = GHQbKey.Compute(name);

            if (!sections.TryGetValue(key, out int offset))
            {
                return Array.Empty<int[]>();
            }

            return qb.ReadIntegerArrayArray(offset);
        }
    }
}
