
using System;
using System.IO;
using System.Text;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHFsbCrypto
    {
        public static byte[] GenerateFsb4Key(string fileName)
        {
            string name = Path.GetFileName(fileName)
                .ToLowerInvariant();

            if (name.EndsWith(".xen", StringComparison.Ordinal) ||
                name.EndsWith(".ps3", StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - 4);
            }

            if (name.EndsWith(".fsb", StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - 4);
            }

            if (name.StartsWith("adlc", StringComparison.Ordinal))
            {
                name = name.Substring(1);
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "Invalid FSB file name.",
                    nameof(fileName));
            }

            byte[] source = Encoding.UTF8.GetBytes(name);
            var intermediate = new byte[32];

            uint state = uint.MaxValue;

            for (int i = 0; i < intermediate.Length; i++)
            {
                state ^= ComputeByteCrc(
                    source[i % source.Length]);

                intermediate[i] =
                    source[(int)(state % (uint)source.Length)];
            }

            var key = new byte[31];
            int length = 0;

            foreach (byte value in intermediate.AsSpan(0, 31))
            {
                state ^= ComputeByteCrc(value);
                state >>= length & 3;

                byte next = (byte)(state & 0xFF);

                if (next == 0)
                {
                    break;
                }

                key[length++] = next;
            }

            if (length == 0)
            {
                throw new InvalidDataException(
                    "Generated FSB key is empty.");
            }

            Array.Resize(ref key, length);

            return key;
        }

        public static void DecryptFsb4(
            Span<byte> data,
            ReadOnlySpan<byte> key,
            long offset = 0)
        {
            if (key.IsEmpty)
            {
                throw new ArgumentException(
                    "FSB key cannot be empty.",
                    nameof(key));
            }

            if (offset < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(offset));
            }

            int keyIndex = (int)(offset % key.Length);

            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)(
                    ReverseBits(data[i]) ^ key[keyIndex]);

                keyIndex++;

                if (keyIndex == key.Length)
                {
                    keyIndex = 0;
                }
            }
        }

        private static uint ComputeByteCrc(byte value)
        {
            uint crc = uint.MaxValue ^ value;

            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0
                    ? (crc >> 1) ^ 0xEDB88320u
                    : crc >> 1;
            }

            return crc;
        }

        private static byte ReverseBits(byte value)
        {
            uint bits = value;

            bits = ((bits & 0x55u) << 1) |
                   ((bits >> 1) & 0x55u);

            bits = ((bits & 0x33u) << 2) |
                   ((bits >> 2) & 0x33u);

            bits = ((bits & 0x0Fu) << 4) |
                   ((bits >> 4) & 0x0Fu);

            return (byte)bits;
        }
    }
}
