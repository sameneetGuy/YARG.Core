#pragma warning disable CA2022 // These tests intentionally exercise Stream.Read and its return value.
using System;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHFsbAudioStreamTests
    {
        private string _directory = null!;
        private string _path = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "YargFsbStream-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "AllNightmareLong_1.fsb.xen");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        private GHFsbReader Open(bool encrypted = false)
        {
            GHFsbTestData.Write(_path, GHFsbTestData.Create(3, 5), encrypted);
            return GHFsbReader.Open(_path);
        }

        [TestCase(false, 0)]
        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 0)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public void Read_ReturnsExactStemBytes(bool encrypted, int index)
        {
            using var stream = Open(encrypted).OpenAudioStream(index);
            using var output = new MemoryStream();
            stream.CopyTo(output, 137);
            Assert.That(output.ToArray(), Is.EqualTo(GHFsbTestData.ExpectedStream(index, 5)));
            Assert.That(stream.Position, Is.EqualTo(stream.Length));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Seek_ReadsAcrossFrameBoundary(bool encrypted)
        {
            using var stream = Open(encrypted).OpenAudioStream(1);
            var expected = GHFsbTestData.ExpectedStream(1, 5);
            Assert.That(stream.Seek(379, SeekOrigin.Begin), Is.EqualTo(379));
            var buffer = new byte[420];
            Array.Fill(buffer, (byte)0xAA);
            Assert.That(stream.Read(buffer, 7, 400), Is.EqualTo(400));
            Assert.That(buffer.AsSpan(7, 400).ToArray(), Is.EqualTo(expected.AsSpan(379, 400).ToArray()));
            Assert.That(buffer[6], Is.EqualTo(0xAA));
            Assert.That(buffer[407], Is.EqualTo(0xAA));
            Assert.That(stream.Seek(-390, SeekOrigin.Current), Is.EqualTo(389));
            Span<byte> span = stackalloc byte[17];
            Assert.That(stream.Read(span), Is.EqualTo(17));
            Assert.That(span.ToArray(), Is.EqualTo(expected.AsSpan(389, 17).ToArray()));
            Assert.That(stream.Seek(-9, SeekOrigin.End), Is.EqualTo(expected.Length - 9));
            Assert.That(stream.Read(buffer, 0, buffer.Length), Is.EqualTo(9));
            Assert.That(buffer.AsSpan(0, 9).ToArray(), Is.EqualTo(expected.AsSpan(expected.Length - 9).ToArray()));
        }

        [Test]
        public void Streams_HaveIndependentPositionsAndLifetime()
        {
            var reader = Open(true);
            using var a = reader.OpenAudioStream(0);
            using var b = reader.OpenAudioStream(2);
            a.Position = 500;
            b.Position = 900;
            Assert.That(a.ReadByte(), Is.EqualTo(GHFsbTestData.ExpectedStream(0, 5)[500]));
            Assert.That(b.ReadByte(), Is.EqualTo(GHFsbTestData.ExpectedStream(2, 5)[900]));
            Assert.That(a.Position, Is.EqualTo(501));
            a.Dispose();
            Assert.That(b.ReadByte(), Is.EqualTo(GHFsbTestData.ExpectedStream(2, 5)[901]));
        }

        [Test]
        public void Seek_BeyondEndAndBack()
        {
            using var stream = Open().OpenAudioStream(0);
            stream.Seek(100, SeekOrigin.End);
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
            stream.Position = 0;
            Assert.That(stream.ReadByte(), Is.EqualTo(255));
            Assert.Throws<IOException>(() => stream.Seek(-1, SeekOrigin.Begin));
            Assert.That(stream.Position, Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stream.Seek(0, (SeekOrigin)99));
        }

        [Test]
        public void Stream_IsReadOnlyAndValidatesArguments()
        {
            using var stream = Open().OpenAudioStream(0);
            Assert.That(stream.CanRead && stream.CanSeek, Is.True);
            Assert.That(stream.CanWrite, Is.False);
            Assert.That(stream.Read(Array.Empty<byte>(), 0, 0), Is.Zero);
            Assert.That(stream.Position, Is.Zero);
            Assert.Throws<ArgumentNullException>(() => stream.Read(null!, 0, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stream.Read(new byte[4], -1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stream.Read(new byte[4], 3, 2));
            Assert.Throws<NotSupportedException>(() => stream.Write(new byte[1], 0, 1));
            Assert.Throws<NotSupportedException>(() => stream.SetLength(0));
        }

        [Test]
        public void Dispose_ReleasesHandleAndRejectsReads()
        {
            var reader = Open();
            using var stream = reader.OpenAudioStream(0);
            stream.Dispose();
            stream.Dispose();
            Assert.That(stream.CanRead || stream.CanSeek, Is.False);
            Assert.Throws<ObjectDisposedException>(() => stream.Read(new byte[1], 0, 1));
            Assert.Throws<ObjectDisposedException>(() => stream.Seek(0, SeekOrigin.Begin));
            Assert.Throws<ObjectDisposedException>(() => { _ = stream.Length; });
            Assert.Throws<ObjectDisposedException>(() => { _ = stream.Position; });
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void Open_RejectsInvalidStreamIndex(int index)
        {
            var reader = Open();
            Assert.Throws<ArgumentOutOfRangeException>(() => reader.OpenAudioStream(index));
        }

        [Test]
        public void Open_RejectsUnsupportedSampleRate()
        {
            var data = GHFsbTestData.Create();
            GHFsbTestData.U32(data, 100, 44100);
            File.WriteAllBytes(_path, data);
            var reader = GHFsbReader.Open(_path);
            Assert.Throws<NotSupportedException>(() => reader.OpenAudioStream(0));
        }

        [Test]
        public void Open_RejectsIncompleteFrameGroup()
        {
            var data = GHFsbTestData.Create();
            Array.Resize(ref data, data.Length - 1);
            uint size = (uint)(data.Length - 128);
            GHFsbTestData.U32(data, 12, size);
            GHFsbTestData.U32(data, 84, size);
            File.WriteAllBytes(_path, data);
            var reader = GHFsbReader.Open(_path);
            Assert.Throws<InvalidDataException>(() => reader.OpenAudioStream(0));
        }

        [Test]
        public void Open_InvalidFirstFrame_ReleasesHandle()
        {
            var data = GHFsbTestData.Create();
            data[128] = 0;
            File.WriteAllBytes(_path, data);
            var reader = GHFsbReader.Open(_path);
            Assert.Throws<InvalidDataException>(() => reader.OpenAudioStream(0));
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        [Test]
        public void Read_RejectsCorruptLaterFrame()
        {
            var data = GHFsbTestData.Create();
            data[128 + (2 * 2 + 1) * 384] = 0;
            File.WriteAllBytes(_path, data);
            using var stream = GHFsbReader.Open(_path).OpenAudioStream(1);
            stream.Position = 2 * 384;
            Assert.Throws<InvalidDataException>(() => stream.ReadByte());
        }
        [TestCase(false)]
        [TestCase(true)]
        public void TerminalPadding_RemovesOnlyAffectedStem(bool encrypted)
        {
            var data = GHFsbTestData.Create(3, 5);
            Array.Clear(data, 128 + (4 * 3 + 1) * 384, 384);
            GHFsbTestData.Write(_path, data, encrypted);
            var reader = GHFsbReader.Open(_path);
            for (int i = 0; i < 3; i++)
            {
                using var stream = reader.OpenAudioStream(i);
                var expected = GHFsbTestData.ExpectedStream(i, i == 1 ? 4 : 5);
                Assert.That(stream.Length, Is.EqualTo(expected.Length));
                using var output = new MemoryStream();
                stream.CopyTo(output, 137);
                Assert.That(output.ToArray(), Is.EqualTo(expected));
                Assert.That(stream.ReadByte(), Is.EqualTo(-1));
                stream.Seek(-17, SeekOrigin.End);
                var tail = new byte[17];
                stream.ReadExactly(tail);
                Assert.That(tail, Is.EqualTo(expected.AsSpan(expected.Length - 17).ToArray()));
            }
            Assert.That(reader.Sample.SampleCount, Is.EqualTo(5760u));
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.None);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InteriorZeroFrame_IsRejected(bool encrypted)
        {
            var data = GHFsbTestData.Create(2, 5);
            Array.Clear(data, 128 + (2 * 2 + 1) * 384, 384);
            GHFsbTestData.Write(_path, data, encrypted);
            using var stream = GHFsbReader.Open(_path).OpenAudioStream(1);
            stream.Position = 2 * 384;
            Assert.Throws<InvalidDataException>(() => stream.ReadByte());
        }

        [Test]
        public void NonzeroInvalidTerminalFrame_IsRejected()
        {
            var data = GHFsbTestData.Create(2, 5);
            data[128 + (4 * 2 + 1) * 384] = 0;
            GHFsbTestData.Write(_path, data);
            using var stream = GHFsbReader.Open(_path).OpenAudioStream(1);
            Assert.That(stream.Length, Is.EqualTo(5 * 384));
            stream.Seek(-384, SeekOrigin.End);
            Assert.Throws<InvalidDataException>(() => stream.ReadByte());
        }

        [Test]
        public void TwoTerminalZeroFrames_AreNotSilentlyDiscarded()
        {
            var data = GHFsbTestData.Create(2, 5);
            Array.Clear(data, 128 + (3 * 2 + 1) * 384, 384);
            Array.Clear(data, 128 + (4 * 2 + 1) * 384, 384);
            GHFsbTestData.Write(_path, data);
            using var stream = GHFsbReader.Open(_path).OpenAudioStream(1);
            Assert.That(stream.Length, Is.EqualTo(4 * 384));
            stream.Seek(-384, SeekOrigin.End);
            Assert.Throws<InvalidDataException>(() => stream.ReadByte());
        }

    }
}

#pragma warning restore CA2022
