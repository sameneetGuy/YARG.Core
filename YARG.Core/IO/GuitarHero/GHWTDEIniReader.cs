using System;
using System.Globalization;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTDEIniReader
    {
        public static GHWTDEMetadata? Read(string path)
        {
            using var reader = File.OpenText(path);
            return Parse(reader);
        }

        internal static GHWTDEMetadata? Parse(TextReader reader)
        {
            var metadata = new GHWTDEMetadata();

            string section = string.Empty;
            bool hasSongInfo = false;

            string? line;

            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();

                if (line.Length == 0 ||
                    line.StartsWith(";") ||
                    line.StartsWith("#"))
                {
                    continue;
                }

                if (line.StartsWith("[") &&
                    line.EndsWith("]"))
                {
                    section = line
                        .Substring(1, line.Length - 2)
                        .Trim()
                        .ToLowerInvariant();

                    if (section == "songinfo")
                    {
                        hasSongInfo = true;
                    }

                    continue;
                }

                int separator = line.IndexOf('=');

                if (separator <= 0)
                {
                    continue;
                }

                string key = line
                    .Substring(0, separator)
                    .Trim()
                    .ToLowerInvariant();

                string value = line
                    .Substring(separator + 1)
                    .Trim();

                if (section == "modinfo")
                {
                    if (key == "author")
                    {
                        metadata.ModAuthor = value;
                    }

                    continue;
                }

                if (section != "songinfo")
                {
                    continue;
                }

                switch (key)
                {
                    case "checksum":
                        metadata.Checksum = value;
                        break;

                    case "title":
                        metadata.Title = value;
                        break;

                    case "artist":
                        metadata.Artist = value;
                        break;

                    case "year":
                        metadata.Year = value;
                        break;

                    case "genre":
                        metadata.Genre = value;
                        break;

                    case "singer":
                        metadata.Singer = value;
                        break;

                    case "gamecategory":
                        metadata.GameCategory = value;
                        break;

                    case "originalartist":
                        metadata.IsOriginalArtist =
                            value == "1" ||
                            string.Equals(
                                value,
                                "true",
                                StringComparison.OrdinalIgnoreCase);
                        break;

                    case "volume":
                        if (float.TryParse(
                            value,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out float volume))
                        {
                            metadata.Volume = volume;
                        }
                        break;
                }
            }

            if (!hasSongInfo ||
                string.IsNullOrWhiteSpace(metadata.Title) ||
                string.IsNullOrWhiteSpace(metadata.Checksum))
            {
                return null;
            }

            return metadata;
        }
    }
}