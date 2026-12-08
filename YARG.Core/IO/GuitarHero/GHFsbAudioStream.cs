using System;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHFsbAudioStream : Stream
    {
        private readonly FileStream _source;
        private readonly byte[] _key;
        private readonly long _dataOffset;
        private readonly int _streamCount;
        private readonly int _streamIndex;
        private long _length;

        private readonly byte[] _frameBuffer =
            new byte[GHMp3FrameReader.FrameSize];

        private long _cachedFrame = -1;
        private long _position;
        private bool _disposed;

        public GHFsbAudioStream(
            GHFsbReader reader,
            int streamIndex)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(
                    nameof(reader));
            }

            _streamCount = reader.Sample.StreamCount;

            if (streamIndex < 0 ||
                streamIndex >= _streamCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(streamIndex));
            }

            if (reader.Sample.IsXma ||
                reader.Sample.SampleRate !=
                    GHMp3FrameReader.SampleRate)
            {
                throw new NotSupportedException(
                    "Unsupported FSB audio format.");
            }

            long groupSize =
                (long)_streamCount *
                GHMp3FrameReader.FrameSize;

            if (reader.Header.DataSize % groupSize != 0)
            {
                throw new InvalidDataException(
                    "Incomplete interleaved MP3 frame group.");
            }

            _streamIndex = streamIndex;
            _dataOffset = reader.Header.DataOffset;

            _length =
                reader.Header.DataSize / _streamCount;

            _key = reader.IsEncrypted
                ? GHFsbCrypto.GenerateFsb4Key(
                    Path.GetFileName(reader.FilePath))
                : Array.Empty<byte>();

            _source = File.OpenRead(reader.FilePath);

            try
            {
                RemoveTerminalPadding();
				LoadFrame(0);
            }
            catch
            {
                _source.Dispose();
                throw;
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
            set
            {
                Seek(value, SeekOrigin.Begin);
            }
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(
                    nameof(buffer));
            }

            if (offset < 0 || count < 0 ||
                offset > buffer.Length ||
                count > buffer.Length - offset)
            {
                throw new ArgumentOutOfRangeException();
            }

            return Read(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            EnsureNotDisposed();

            if (_position >= _length ||
                buffer.IsEmpty)
            {
                return 0;
            }

            int remaining = (int)Math.Min(
                buffer.Length,
                _length - _position);

            int totalRead = 0;

            while (remaining > 0)
            {
                long frameIndex =
                    _position /
                    GHMp3FrameReader.FrameSize;

                int frameOffset = (int)(
                    _position %
                    GHMp3FrameReader.FrameSize);

                LoadFrame(frameIndex);

                int available =
                    GHMp3FrameReader.FrameSize -
                    frameOffset;

                int toCopy = Math.Min(
                    remaining, available);

                _frameBuffer
                    .AsSpan(frameOffset, toCopy)
                    .CopyTo(buffer.Slice(
                        totalRead, toCopy));

                _position += toCopy;
                totalRead += toCopy;
                remaining -= toCopy;
            }

            return totalRead;
        }

        private void LoadFrame(long frameIndex)
        {
            if (_cachedFrame == frameIndex)
            {
                return;
            }

            _cachedFrame = -1;

            long physicalOffset = checked(
                _dataOffset +
                (frameIndex * _streamCount +
                    _streamIndex) *
                GHMp3FrameReader.FrameSize);

            _source.Position = physicalOffset;

            int totalRead = 0;

            while (totalRead < _frameBuffer.Length)
            {
                int read = _source.Read(
                    _frameBuffer,
                    totalRead,
                    _frameBuffer.Length - totalRead);

                if (read == 0)
                {
                    throw new EndOfStreamException(
                        "Incomplete FSB audio frame.");
                }

                totalRead += read;
            }

            if (_key.Length > 0)
            {
                GHFsbCrypto.DecryptFsb4(
                    _frameBuffer,
                    _key,
                    physicalOffset);
            }

            if (!GHMp3FrameReader.IsSupportedFrame(
                _frameBuffer))
            {
                throw new InvalidDataException(
                    $"Invalid or unsupported MP3 frame " +
                    $"{frameIndex} in stream {_streamIndex}.");
            }

            _cachedFrame = frameIndex;
        }

        public override long Seek(
            long offset,
            SeekOrigin origin)
        {
            EnsureNotDisposed();

            long target;

            switch (origin)
            {
                case SeekOrigin.Begin:
                    target = offset;
                    break;

                case SeekOrigin.Current:
                    target = checked(_position + offset);
                    break;

                case SeekOrigin.End:
                    target = checked(_length + offset);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(origin));
            }

            if (target < 0)
            {
                throw new IOException(
                    "Cannot seek before the stream beginning.");
            }

            _position = target;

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
            byte[] buffer,
            int offset,
            int count)
        {
            throw new NotSupportedException();
        }

		private void RemoveTerminalPadding()
		{
			// Terminal padding has only been confirmed
			// in interleaved multi-stream containers.
			if (_streamCount <= 1 ||
				_length <= GHMp3FrameReader.FrameSize)
			{
				return;
			}

			long lastFrame =
				_length / GHMp3FrameReader.FrameSize - 1;

			long physicalOffset = checked(
				_dataOffset +
				(lastFrame * _streamCount + _streamIndex) *
				GHMp3FrameReader.FrameSize);

			_source.Position = physicalOffset;

			int totalRead = 0;

			while (totalRead < _frameBuffer.Length)
			{
				int read = _source.Read(
					_frameBuffer,
					totalRead,
					_frameBuffer.Length - totalRead);

				if (read == 0)
				{
					throw new EndOfStreamException(
						"Truncated terminal FSB frame.");
				}

				totalRead += read;
			}

			if (_key.Length > 0)
			{
				GHFsbCrypto.DecryptFsb4(
					_frameBuffer, _key, physicalOffset);
			}

			bool allZero = true;

			foreach (byte value in _frameBuffer)
			{
				if (value != 0)
				{
					allZero = false;
					break;
				}
			}

			if (allZero)
			{
				_length -= GHMp3FrameReader.FrameSize;
			}

			_cachedFrame = -1;
		}

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;

                if (disposing)
                {
                    _source.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(GHFsbAudioStream));
            }
        }
    }
}
