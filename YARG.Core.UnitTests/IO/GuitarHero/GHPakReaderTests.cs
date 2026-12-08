using System;
using System.Buffers.Binary;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHPakReaderTests
    {
        private static void WriteUInt32(
            byte[] data, int offset, uint value)
        {
            BinaryPrimitives.WriteUInt32BigEndian(
                data.AsSpan(offset, 4), value);
        }

        private static byte[] CreatePak()
        {
            byte[] data = new byte[256];

            // First entry
            WriteUInt32(data, 0, GHPakReader.TYPE_QB);
            WriteUInt32(data, 4, 128);
            WriteUInt32(data, 8, 4);
            WriteUInt32(data, 20, 0x12345678);

            // Second entry (relative offset: 132 - 32)
            WriteUInt32(data, 32, GHPakReader.TYPE_QS);
            WriteUInt32(data, 36, 100);
            WriteUInt32(data, 40, 4);
            WriteUInt32(data, 52, 0x12345678);

            // End marker
            WriteUInt32(data, 64, 0x2CB3EF3B);

            // First entry data
            data[128] = 0x11;
            data[129] = 0x22;
            data[130] = 0x33;
            data[131] = 0x44;

            // Second entry data
            data[132] = 0x55;
            data[133] = 0x66;
            data[134] = 0x77;
            data[135] = 0x88;

            return data;
        }

        [Test]
        public void ReadEntries_ValidPak()
        {
            using var stream = new MemoryStream(CreatePak());

            var entries = GHPakReader.ReadEntries(stream);

            Assert.That(entries.Count, Is.EqualTo(2));

            Assert.That(entries[0].Type,
                Is.EqualTo(GHPakReader.TYPE_QB));

            Assert.That(entries[0].Offset, Is.EqualTo(128));
            Assert.That(entries[0].Size, Is.EqualTo(4));

            Assert.That(entries[1].Type,
                Is.EqualTo(GHPakReader.TYPE_QS));

            Assert.That(entries[1].Offset, Is.EqualTo(132));
        }

        [Test]
        public void ReadEntry_ReturnsCorrectData()
        {
            using var stream = new MemoryStream(CreatePak());

            var entries = GHPakReader.ReadEntries(stream);

            byte[] data = GHPakReader.ReadEntry(
                stream, entries[1]);

            Assert.That(data, Is.EqualTo(
                new byte[] { 0x55, 0x66, 0x77, 0x88 }));
        }

        [Test]
        public void ReadEntries_RejectsInvalidOffset()
        {
            byte[] data = CreatePak();

            WriteUInt32(data, 4, 9999);

            using var stream = new MemoryStream(data);

            Assert.Throws<InvalidDataException>(() =>
                GHPakReader.ReadEntries(stream));
        }

        [Test]
        public void ReadEntries_RejectsMissingEndMarker()
        {
            byte[] data = CreatePak();

            WriteUInt32(data, 64, 0);

            using var stream = new MemoryStream(data);

            Assert.Throws<InvalidDataException>(() =>
                GHPakReader.ReadEntries(stream));
        }

        [Test]
        public void ReadEntries_RejectsCompressedPak()
        {
            byte[] data = CreatePak();

            WriteUInt32(data, 0, 0x43484E4B);

            using var stream = new MemoryStream(data);

            Assert.Throws<NotSupportedException>(() =>
                GHPakReader.ReadEntries(stream));
        }
    }
}