
using System;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHFsbSingleAudioStream : Stream
    {
        private readonly FileStream _source;
        private readonly byte[] _key;
        private readonly long _dataOffset;
        private readonly long _length;

        private long _position;
        private bool _disposed;

        public long FrameCount { get; }

        public long EncodedSampleCount =>
            FrameCount * GHMp3FrameReader.SamplesPerFrame;

        public GHFsbSingleAudioStream(GHFsbReader reader)
        {
            if (reader == null)
                throw new ArgumentNullException(nameof(reader));

            if (reader.Sample.StreamCount != 1)
            {
                throw new NotSupportedException(
                    "Expected a single audio stream.");
            }

            if (reader.Sample.IsXma ||
                reader.Sample.SampleRate !=
                    GHMp3FrameReader.SampleRate)
            {
                throw new NotSupportedException(
                    "Unsupported FSB audio format.");
            }

            _dataOffset = reader.Header.DataOffset;
            _length = reader.Header.DataSize;

            _key = reader.IsEncrypted
                ? GHFsbCrypto.GenerateFsb4Key(
                    Path.GetFileName(reader.FilePath))
                : Array.Empty<byte>();

            _source = File.OpenRead(reader.FilePath);

            try
            {
                FrameCount = ValidateFrames();
            }
            catch
            {
                _source.Dispose();
                throw;
            }
        }

        private long ValidateFrames()
        {
            byte[] header = new byte[4];

            long offset = 0;
            long frames = 0;

            while (offset < _length)
            {
                if (_length - offset < header.Length)
                {
                    throw new InvalidDataException(
                        "Truncated MP3 header.");
                }

                ReadAt(offset, header.AsSpan());

                if (!GHMp3FrameReader.TryGetFrameSize(
                    header, out int frameSize))
                {
                    throw new InvalidDataException(
                        $"Invalid MP3 frame {frames} " +
                        $"at offset {offset}.");
                }

                if (frameSize > _length - offset)
                {
                    throw new InvalidDataException(
                        $"Truncated MP3 frame {frames}.");
                }

                offset += frameSize;
                frames++;
            }

            if (frames == 0)
                throw new InvalidDataException("Empty MP3 stream.");

            return frames;
        }

        private void ReadAt(long offset, Span<byte> buffer)
        {
            long physicalOffset = checked(_dataOffset + offset);

            _source.Position = physicalOffset;

            int total = 0;

            while (total < buffer.Length)
            {
                int read = _source.Read(buffer.Slice(total));

                if (read == 0)
                    throw new EndOfStreamException();

                total += read;
            }

            if (_key.Length > 0)
            {
                GHFsbCrypto.DecryptFsb4(
                    buffer, _key, physicalOffset);
            }
        }

        public override bool CanRead => !_disposed;
        public override bool CanSeek => !_disposed;
        public override bool CanWrite => false;

        public override long Length
        {
            get
            {
                EnsureNotDisposed();
                return _length;
            }
        }

        public override long Position
        {
            get
            {
                EnsureNotDisposed();
                return _position;
            }

            set => Seek(value, SeekOrigin.Begin);
        }

        public override int Read(
            byte[] buffer, int offset, int count)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            return Read(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            EnsureNotDisposed();

            if (_position >= _length || buffer.IsEmpty)
                return 0;

            int count = (int)Math.Min(
                buffer.Length, _length - _position);

            ReadAt(_position, buffer.Slice(0, count));

            _position += count;

            return count;
        }

        public override long Seek(
            long offset, SeekOrigin origin)
        {
            EnsureNotDisposed();

            long position;

            switch (origin)
            {
                case SeekOrigin.Begin:
                    position = offset;
                    break;

                case SeekOrigin.Current:
                    position = checked(_position + offset);
                    break;

                case SeekOrigin.End:
                    position = checked(_length + offset);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(origin));
            }

            if (position < 0)
                throw new IOException("Negative stream position.");

            _position = position;

            return _position;
        }

        public override void Flush()
        {
            EnsureNotDisposed();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(
            byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                    _source.Dispose();

                _disposed = true;
            }

            base.Dispose(disposing);
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(GHFsbSingleAudioStream));
            }
        }
    }
}
