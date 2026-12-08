
using System;
using System.Collections.Generic;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTDEChartLocator
    {
        private const uint TYPE_SECTION_SCRIPT = 0x00200700;

        public static GHPakEntry FindChartEntry(
            string pakPath,
            IEnumerable<GHPakEntry> entries,
            string checksum)
        {
            uint fretbarsKey = GHQbKey.Compute(
                $"{checksum}_fretbars");

            uint timesigKey = GHQbKey.Compute(
                $"{checksum}_timesig");

            uint expertKey = GHQbKey.Compute(
                $"{checksum}_song_expert");

            var matches = new List<GHPakEntry>();
            var diagnostics = new List<string>();

            foreach (var entry in entries)
            {
                if (entry.Type != GHPakReader.TYPE_QB)
                {
                    continue;
                }

                try
                {
                    byte[] data = GHPakReader.ReadEntry(
                        pakPath, entry);

                    var qb = new GHQbReader(data);

                    // Script packages are not chart packages
                    // in the currently supported WTDE layout.
                    if (qb.Length >= 32 &&
                        qb.ReadType(28) == TYPE_SECTION_SCRIPT)
                    {
                        diagnostics.Add(
                            $"QB 0x{entry.FullName:X8}: " +
                            "script candidate skipped.");

                        continue;
                    }

                    var sections = qb.BuildSectionIndex();

                    bool hasFretbars = sections.TryGetValue(
                        fretbarsKey, out int fretbarsOffset);

                    bool hasTimesig = sections.TryGetValue(
                        timesigKey, out int timesigOffset);

                    bool hasExpert = sections.TryGetValue(
                        expertKey, out int expertOffset);

                    if (!hasFretbars ||
                        !hasTimesig ||
                        !hasExpert)
                    {
                        diagnostics.Add(
                            $"QB 0x{entry.FullName:X8}: " +
                            $"Fretbars={hasFretbars}, " +
                            $"Timesig={hasTimesig}, " +
                            $"Expert={hasExpert}.");

                        continue;
                    }

                    // Confirm that the required sections
                    // have the expected array types.
                    if (qb.ReadType(fretbarsOffset) !=
                            GHQbReader.TYPE_ARRAY_INTEGER ||
                        qb.ReadType(timesigOffset) !=
                            GHQbReader.TYPE_ARRAY_ARRAY ||
                        qb.ReadType(expertOffset) !=
                            GHQbReader.TYPE_ARRAY_INTEGER)
                    {
                        diagnostics.Add(
                            $"QB 0x{entry.FullName:X8}: " +
                            "unexpected chart array types.");

                        continue;
                    }

                    matches.Add(entry);
                }
                catch (Exception ex) when (
                    ex is InvalidDataException ||
                    ex is NotSupportedException)
                {
                    diagnostics.Add(
                        $"QB 0x{entry.FullName:X8}: " +
                        $"{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (matches.Count == 1)
            {
                return matches[0];
            }

            if (matches.Count > 1)
            {
                throw new InvalidDataException(
                    $"Multiple chart QBs found for " +
                    $"'{checksum}': {matches.Count}.");
            }

            throw new InvalidDataException(
                $"No supported chart QB found for " +
                $"'{checksum}'." +
                Environment.NewLine +
                string.Join(
                    Environment.NewLine, diagnostics));
        }
    }
}
