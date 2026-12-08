using System;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHFsbReaderTests
    {
        private string _directory = null!;
        private string _path = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "YargFsb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "AllNightmareLong_1.fsb.xen");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        [TestCase(false)]
        [TestCase(true)]
        public void Open_ReadsMetadata(bool encrypted)
        {
            GHFsbTestData.Write(_path, GHFsbTestData.Create(), encrypted);
            var reader = GHFsbReader.Open(_path);
            Assert.That(reader.IsEncrypted, Is.EqualTo(encrypted));
            Assert.That(reader.Header.Version, Is.EqualTo(0x40000u));
            Assert.That(reader.Header.Flags, Is.EqualTo(0x20u));
            Assert.That(reader.Header.EntryCount, Is.EqualTo(1u));
            Assert.That(reader.Header.HeadersSize, Is.EqualTo(80u));
            Assert.That(reader.Header.DataOffset, Is.EqualTo(128L));
            Assert.That(reader.Header.DataSize, Is.EqualTo(3840u));
            Assert.That(reader.Sample.Name, Is.EqualTo("synthetic.wav"));
            Assert.That(reader.Sample.Channels, Is.EqualTo(4));
            Assert.That(reader.Sample.StreamCount, Is.EqualTo(2));
            Assert.That(reader.Sample.SampleRate, Is.EqualTo(48000u));
            Assert.That(reader.Sample.SampleCount, Is.EqualTo(5760u));
            Assert.That(reader.Sample.Duration, Is.EqualTo(0.12).Within(1e-9));
            Assert.That(reader.Sample.IsXma, Is.False);
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        [TestCase(0)]
        [TestCase(47)]
        public void Open_RejectsTruncatedMainHeader(int length)
        {
            File.WriteAllBytes(_path, new byte[length]);
            Assert.Throws<EndOfStreamException>(() => GHFsbReader.Open(_path));
        }

        [Test]
        public void Open_RejectsTruncatedData()
        {
            var data = GHFsbTestData.Create();
            Array.Resize(ref data, data.Length - 1);
            File.WriteAllBytes(_path, data);
            Assert.Throws<InvalidDataException>(() => GHFsbReader.Open(_path));
        }

        [TestCase(8, 79u)]
        [TestCase(12, 0u)]
        [TestCase(12, 999999u)]
        [TestCase(80, 0u)]
        [TestCase(84, 1u)]
        [TestCase(100, 0u)]
        public void Open_RejectsInvalidUInt32Fields(int offset, uint value)
        {
            var data = GHFsbTestData.Create();
            GHFsbTestData.U32(data, offset, value);
            File.WriteAllBytes(_path, data);
            Assert.Throws<InvalidDataException>(() => GHFsbReader.Open(_path));
        }

        [TestCase(48, 79)]
        [TestCase(48, 81)]
        [TestCase(110, 0)]
        public void Open_RejectsInvalidUInt16Fields(int offset, int value)
        {
            var data = GHFsbTestData.Create();
            GHFsbTestData.U16(data, offset, (ushort)value);
            File.WriteAllBytes(_path, data);
            Assert.Throws<InvalidDataException>(() => GHFsbReader.Open(_path));
        }

        [TestCase(4, 2u)]
        [TestCase(16, 0x30000u)]
        [TestCase(96, 0x01000000u)]
        public void Open_RejectsUnsupportedFields(int offset, uint value)
        {
            var data = GHFsbTestData.Create();
            GHFsbTestData.U32(data, offset, value);
            File.WriteAllBytes(_path, data);
            Assert.Throws<NotSupportedException>(() => GHFsbReader.Open(_path));
        }

        [Test]
        public void Open_RejectsOddChannels()
        {
            var data = GHFsbTestData.Create();
            GHFsbTestData.U16(data, 110, 3);
            File.WriteAllBytes(_path, data);
            Assert.Throws<NotSupportedException>(() => GHFsbReader.Open(_path));
        }

        [Test]
        public void Open_RejectsInvalidSignature()
        {
            var data = GHFsbTestData.Create();
            Array.Clear(data, 0, 4);
            File.WriteAllBytes(_path, data);
            Assert.Throws<InvalidDataException>(() => GHFsbReader.Open(_path));
        }
    }
}
