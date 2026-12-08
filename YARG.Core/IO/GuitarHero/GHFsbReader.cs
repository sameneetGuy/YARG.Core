using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHFsbReader
    {
        public string FilePath { get; }

        public GHFsbHeader Header { get; }

        public GHFsbSample Sample { get; }

        public bool IsEncrypted { get; }

        private GHFsbReader(
            string filePath,
            GHFsbHeader header,
            GHFsbSample sample,
            bool isEncrypted)
        {
            FilePath = filePath;
            Header = header;
            Sample = sample;
            IsEncrypted = isEncrypted;
        }

        public static GHFsbReader Open(string path)
        {
            using var stream = File.OpenRead(path);

            byte[] headerData = new byte[48];

            ReadExactly(stream, headerData);

            bool encrypted = !HasFsb4Magic(headerData);

            byte[] key = encrypted
                ? GHFsbCrypto.GenerateFsb4Key(
                    Path.GetFileName(path))
                : Array.Empty<byte>();

            if (encrypted)
            {
                GHFsbCrypto.DecryptFsb4(headerData, key);
            }

            if (!HasFsb4Magic(headerData))
            {
                throw new InvalidDataException(
                    "Invalid or unsupported FSB signature.");
            }

            var header = new GHFsbHeader(
                ReadUInt32(headerData, 16),
                ReadUInt32(headerData, 20),
                ReadUInt32(headerData, 4),
                ReadUInt32(headerData, 8),
                ReadUInt32(headerData, 12));

            if (header.Version != 0x00040000u)
            {
                throw new NotSupportedException(
                    "Unsupported FSB4 version.");
            }

            if (header.EntryCount != 1)
            {
                throw new NotSupportedException(
                    "Only single-entry FSB4 files are supported.");
            }

            if (header.HeadersSize < 80)
            {
                throw new InvalidDataException(
                    "Invalid FSB sample header size.");
            }

            if (header.DataOffset > stream.Length ||
                header.DataSize >
                    stream.Length - header.DataOffset)
            {
                throw new InvalidDataException(
                    "FSB audio data exceeds file boundaries.");
            }

            if (header.DataSize == 0)
            {
                throw new InvalidDataException(
                    "FSB contains no audio data.");
            }

            byte[] sampleData = new byte[80];

            ReadExactly(stream, sampleData);

            if (encrypted)
            {
                GHFsbCrypto.DecryptFsb4(
                    sampleData, key, 48);
            }

            var sample = new GHFsbSample(
                ReadUInt16(sampleData, 0),
                Encoding.ASCII.GetString(
                    sampleData, 2, 30).TrimEnd('\0'),
                ReadUInt32(sampleData, 32),
                ReadUInt32(sampleData, 36),
                ReadUInt32(sampleData, 40),
                ReadUInt32(sampleData, 44),
                ReadUInt32(sampleData, 48),
                ReadUInt32(sampleData, 52),
                ReadUInt16(sampleData, 62));

            if (sample.HeaderSize < 80 ||
                sample.HeaderSize > header.HeadersSize)
            {
                throw new InvalidDataException(
                    "Invalid sample header boundaries.");
            }

            if (sample.CompressedSize != header.DataSize)
            {
                throw new InvalidDataException(
                    "Inconsistent compressed audio size.");
            }

            if (sample.SampleRate == 0 ||
                sample.SampleCount == 0 ||
                sample.Channels == 0)
            {
                throw new InvalidDataException(
                    "Invalid audio metadata.");
            }

            if (sample.IsXma)
            {
                throw new NotSupportedException(
                    "XMA audio is not supported yet.");
            }

            if ((sample.Channels & 1) != 0)
            {
                throw new NotSupportedException(
                    "Only stereo stream pairs are supported.");
            }

            return new GHFsbReader(
                path, header, sample, encrypted);
        }

		public Stream OpenAudioStream(int streamIndex)
		{
			if (streamIndex < 0 ||
				streamIndex >= Sample.StreamCount)
			{
				throw new ArgumentOutOfRangeException(
					nameof(streamIndex));
			}

			if (Sample.StreamCount == 1)
			{
				return new GHFsbSingleAudioStream(this);
			}

			return new GHFsbAudioStream(this, streamIndex);
		}

        private static bool HasFsb4Magic(
            ReadOnlySpan<byte> data)
        {
            return data.Length >= 4 &&
                   data[0] == 0x46 &&
                   data[1] == 0x53 &&
                   data[2] == 0x42 &&
                   data[3] == 0x34;
        }

        private static uint ReadUInt32(
            byte[] data, int offset)
        {
            return BinaryPrimitives.ReadUInt32LittleEndian(
                data.AsSpan(offset, 4));
        }

        private static ushort ReadUInt16(
            byte[] data, int offset)
        {
            return BinaryPrimitives.ReadUInt16LittleEndian(
                data.AsSpan(offset, 2));
        }

        private static void ReadExactly(
            Stream stream, byte[] buffer)
        {
            int offset = 0;

            while (offset < buffer.Length)
            {
                int read = stream.Read(
                    buffer,
                    offset,
                    buffer.Length - offset);

                if (read == 0)
                {
                    throw new EndOfStreamException(
                        "Unexpected end of FSB file.");
                }

                offset += read;
            }
        }
    }
}
