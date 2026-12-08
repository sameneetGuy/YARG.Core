using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHQsReader
    {
        public static Dictionary<uint, string> Read(byte[] data)
        {
            using var stream = new MemoryStream(data);
            using var reader = new StreamReader(
                stream,
                Encoding.Unicode,
                detectEncodingFromByteOrderMarks: true);

            return Parse(reader);
        }

        internal static Dictionary<uint, string> Parse(
            TextReader reader)
        {
            var strings = new Dictionary<uint, string>();

            string? line;

            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();

                if (line.Length == 0)
                {
                    continue;
                }

                int separator = line.IndexOfAny(
                    new[] { ' ', '\t' });

                if (separator <= 0)
                {
                    continue;
                }

                string key = line.Substring(
                    0, separator);

                if (!uint.TryParse(
                    key,
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture,
                    out uint checksum))
                {
                    continue;
                }

                string value = line.Substring(
                    separator + 1).Trim();

                if (value.Length >= 2 &&
                    value[0] == '"' &&
                    value[value.Length - 1] == '"')
                {
                    value = value.Substring(
                        1, value.Length - 2);
                }

                strings[checksum] = value;
            }

            return strings;
        }
    }
}