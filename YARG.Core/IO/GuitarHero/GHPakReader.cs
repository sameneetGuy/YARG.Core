using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHPakReader
    {
        private const int HEADER_SIZE = 32;
        private const int EXTENDED_NAME_SIZE = 160;

        private const uint LAST_ENTRY = 0x2CB3EF3B;
        private const uint LAST_ENTRY_ALT = 0xB524565F;

        private const uint EXTENDED_NAME_FLAG = 0x20;
        private const uint CHNK_MAGIC = 0x43484E4B;

        public const uint TYPE_SKA = 0x745DCD45;
        public const uint TYPE_QB = 0xA7F505C4;
        public const uint TYPE_QS = 0xCD452536;

        public static List<GHPakEntry> ReadEntries(string path)
        {
            using var stream = File.OpenRead(path);
            return ReadEntries(stream);
        }

        internal static List<GHPakEntry> ReadEntries(Stream stream)
        {
            if (!stream.CanRead || !stream.CanSeek)
            {
                throw new ArgumentException(
                    "PAK stream must be readable and seekable.");
            }

            var entries = new List<GHPakEntry>();

            byte[] buffer = new byte[HEADER_SIZE];
            long firstDataOffset = stream.Length;

            stream.Position = 0;

            while (firstDataOffset - stream.Position >= HEADER_SIZE)
            {
                long headerOffset = stream.Position;

                ReadExactly(stream, buffer);

                uint type = ReadUInt32(buffer, 0);

                if (type == LAST_ENTRY ||
                    type == LAST_ENTRY_ALT)
                {
                    return entries;
                }

                if (type == CHNK_MAGIC)
                {
                    throw new NotSupportedException(
                        "Compressed PAK files are not supported yet.");
                }

                uint relativeOffset = ReadUInt32(buffer, 4);
                uint size = ReadUInt32(buffer, 8);
                uint assetContext = ReadUInt32(buffer, 12);
                uint fullName = ReadUInt32(buffer, 16);
                uint name = ReadUInt32(buffer, 20);
                uint parent = ReadUInt32(buffer, 24);
                uint flags = ReadUInt32(buffer, 28);

                long absoluteOffset = checked(
                    headerOffset + relativeOffset);

                long nextHeader = stream.Position;

                if ((flags & EXTENDED_NAME_FLAG) != 0)
                {
                    nextHeader = checked(
                        nextHeader + EXTENDED_NAME_SIZE);
                }

                if (absoluteOffset < nextHeader ||
                    absoluteOffset > stream.Length ||
                    size > stream.Length - absoluteOffset)
                {
                    throw new InvalidDataException(
                        $"Invalid PAK entry at 0x{headerOffset:X}.");
                }

                firstDataOffset = Math.Min(
                    firstDataOffset, absoluteOffset);

                if (nextHeader > firstDataOffset)
                {
                    throw new InvalidDataException(
                        "PAK header overlaps entry data.");
                }

                entries.Add(new GHPakEntry(
                    type,
                    absoluteOffset,
                    size,
                    assetContext,
                    fullName,
                    name,
                    parent,
                    flags));

                stream.Position = nextHeader;
            }

            throw new InvalidDataException(
                "PAK end marker was not found.");
        }

        public static byte[] ReadEntry(
            string path, GHPakEntry entry)
        {
            using var stream = File.OpenRead(path);
            return ReadEntry(stream, entry);
        }

        internal static byte[] ReadEntry(
            Stream stream, GHPakEntry entry)
        {
            if (entry.Offset < 0 ||
                entry.Offset > stream.Length ||
                entry.Size > stream.Length - entry.Offset)
            {
                throw new InvalidDataException(
                    "PAK entry exceeds file boundaries.");
            }

            if (entry.Size > int.MaxValue)
            {
                throw new NotSupportedException(
                    "PAK entry is too large.");
            }

            byte[] data = new byte[(int)entry.Size];

            stream.Position = entry.Offset;
            ReadExactly(stream, data);

            return data;
        }

        private static uint ReadUInt32(
            byte[] buffer, int offset)
        {
            return BinaryPrimitives.ReadUInt32BigEndian(
                buffer.AsSpan(offset, sizeof(uint)));
        }

        private static void ReadExactly(
            Stream stream, byte[] buffer)
        {
            int offset = 0;

            while (offset < buffer.Length)
            {
                int read = stream.Read(
                    buffer, offset, buffer.Length - offset);

                if (read == 0)
                {
                    throw new EndOfStreamException();
                }

                offset += read;
            }
        }
    }
}