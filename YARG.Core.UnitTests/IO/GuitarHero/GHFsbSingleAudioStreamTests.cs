using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHFsbSingleAudioStreamTests
    {
        private string _directory = null!;
        private string _path = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "YargFsbSingle-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "AllNightmareLong_preview.fsb.xen");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        // Independent known frame sizes; payloads are synthetic, not decodable audio.
        private static byte[] Payload()
        {
            int[] sizes = { 288, 576, 385, 96, 960 };
            byte[] headers = { 0x74, 0xB4, 0x96, 0x14, 0xE4 };
            var data = new byte[sizes.Sum()];
            int offset = 0;
            for (int f = 0; f < sizes.Length; f++)
            {
                for (int i = 0; i < sizes[f]; i++)
                    data[offset + i] = (byte)((f * 37 + i * 13) & 255);
                data[offset] = 0xFF;
                data[offset + 1] = 0xFB;
                data[offset + 2] = headers[f];
                data[offset + 3] = 0x60;
                offset += sizes[f];
            }
            return data;
        }

        private GHFsbReader Open(byte[] payload, bool encrypted = false, uint samples = 5760)
        {
            var data = GHFsbTestData.Create(1, 5);
            Array.Resize(ref data, 128 + payload.Length);
            payload.CopyTo(data, 128);
            GHFsbTestData.U32(data, 12, (uint)payload.Length);
            GHFsbTestData.U32(data, 84, (uint)payload.Length);
            GHFsbTestData.U32(data, 80, samples);
            GHFsbTestData.U32(data, 92, samples - 1);
            GHFsbTestData.U32(data, 96, 0x220);
            GHFsbTestData.Write(_path, data, encrypted);
            return GHFsbReader.Open(_path);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Vbr_ReadsExactBytesAndCountsFrames(bool encrypted)
        {
            var payload = Payload();
            var reader = Open(payload, encrypted, 5000);
            using var stream = (GHFsbSingleAudioStream)reader.OpenAudioStream(0);
            Assert.That(stream.FrameCount, Is.EqualTo(5));
            Assert.That(stream.EncodedSampleCount, Is.EqualTo(5760));
            Assert.That(reader.Sample.SampleCount, Is.EqualTo(5000u));
            Assert.That(stream.Length, Is.EqualTo(payload.Length));
            Assert.That(stream.Position, Is.Zero);
            using var output = new MemoryStream();
            stream.CopyTo(output, 137);
            Assert.That(output.ToArray(), Is.EqualTo(payload));
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Vbr_SeekAcrossUnequalFrames(bool encrypted)
        {
            var payload = Payload();
            using var stream = Open(payload, encrypted).OpenAudioStream(0);
            Assert.That(stream.Seek(281, SeekOrigin.Begin), Is.EqualTo(281));
            var buffer = new byte[600];
            stream.ReadExactly(buffer);
            Assert.That(buffer, Is.EqualTo(payload.AsSpan(281, 600).ToArray()));
            Assert.That(stream.Seek(-20, SeekOrigin.Current), Is.EqualTo(861));
            Span<byte> slice = stackalloc byte[30];
            stream.ReadExactly(slice);
            Assert.That(slice.ToArray(), Is.EqualTo(payload.AsSpan(861, 30).ToArray()));
            stream.Seek(-17, SeekOrigin.End);
            var tail = new byte[17];
            stream.ReadExactly(tail);
            Assert.That(tail, Is.EqualTo(payload.AsSpan(payload.Length - 17).ToArray()));
            stream.Seek(100, SeekOrigin.End);
            Assert.That(stream.ReadByte(), Is.EqualTo(-1));
            stream.Position = 0;
            Assert.That(stream.ReadByte(), Is.EqualTo(255));
            Assert.Throws<IOException>(() => stream.Seek(-1, SeekOrigin.Begin));
        }

        [TestCase(false, 0)]
        [TestCase(true, 288)]
        [TestCase(false, 864)]
        public void InvalidHeader_ReleasesHandle(bool encrypted, int offset)
        {
            var payload = Payload();
            payload[offset] = 0;
            var reader = Open(payload, encrypted);
            Assert.Throws<InvalidDataException>(() => reader.OpenAudioStream(0));
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.None);
        }

        [TestCase(1)]
        [TestCase(959)]
        public void TruncatedFrame_IsRejected(int remove)
        {
            var payload = Payload();
            Array.Resize(ref payload, payload.Length - remove);
            var reader = Open(payload);
            Assert.Throws<InvalidDataException>(() => reader.OpenAudioStream(0));
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.None);
        }

        [Test]
        public void TrailingPartialHeader_IsRejected()
        {
            var payload = Payload();
            Array.Resize(ref payload, payload.Length + 2);
            var reader = Open(payload);
            Assert.Throws<InvalidDataException>(() => reader.OpenAudioStream(0));
        }

        [Test]
        public void Dispose_ReleasesHandleAndRejectsReads()
        {
            using var stream = Open(Payload(), true).OpenAudioStream(0);
            Assert.That(stream.CanRead && stream.CanSeek && !stream.CanWrite, Is.True);
            Assert.Throws<NotSupportedException>(() => stream.SetLength(0));
            Assert.Throws<NotSupportedException>(() => stream.Write(new byte[1], 0, 1));
            stream.Dispose();
            stream.Dispose();
            Assert.That(stream.CanRead || stream.CanSeek, Is.False);
            Assert.Throws<ObjectDisposedException>(() => stream.ReadByte());
            Assert.Throws<ObjectDisposedException>(() => stream.Seek(0, SeekOrigin.Begin));
            using var exclusive = File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.None);
        }
    }
}
