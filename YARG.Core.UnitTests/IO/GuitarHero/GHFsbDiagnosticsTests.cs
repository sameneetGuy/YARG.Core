
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHFsbDiagnosticsTests
    {
        [Test]
        [Explicit]
        public void DiagnoseRealWTDEFrames()
        {
            string? directory =
                Environment.GetEnvironmentVariable(
                    "YARG_TEST_GHWTDE_SONG");

            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore("Song directory not configured.");
                return;
            }

            string musicDirectory = Path.Combine(
                directory, "Content", "MUSIC");

            foreach (string path in Directory.GetFiles(
                musicDirectory, "*.fsb.xen"))
            {
                var reader = GHFsbReader.Open(path);

                int streams = reader.Sample.StreamCount;
                int frameSize = GHMp3FrameReader.FrameSize;

                long frameCount =
                    reader.Header.DataSize /
                    ((long)streams * frameSize);

                long encodedSamples = frameCount *
                    GHMp3FrameReader.SamplesPerFrame;

                TestContext.Out.WriteLine(
                    $"\n=== {Path.GetFileName(path)} ===");

                TestContext.Out.WriteLine(
                    $"Encrypted: {reader.IsEncrypted}");

                TestContext.Out.WriteLine(
                    $"Mode: 0x{reader.Sample.Mode:X8}");

                TestContext.Out.WriteLine(
                    $"Flags: 0x{reader.Header.Flags:X8}");

                TestContext.Out.WriteLine(
                    $"Streams: {streams}");

                TestContext.Out.WriteLine(
                    $"Data offset: {reader.Header.DataOffset}");

                TestContext.Out.WriteLine(
                    $"Data size: {reader.Header.DataSize}");

                TestContext.Out.WriteLine(
                    $"Frames per stream: {frameCount}");

                TestContext.Out.WriteLine(
                    $"Declared samples: {reader.Sample.SampleCount}");

                TestContext.Out.WriteLine(
                    $"Encoded samples: {encodedSamples}");

                TestContext.Out.WriteLine(
                    $"Sample difference: " +
                    $"{encodedSamples - reader.Sample.SampleCount}");

                TestContext.Out.WriteLine(
                    $"Loop start: {reader.Sample.LoopStart}");

                TestContext.Out.WriteLine(
                    $"Loop end: {reader.Sample.LoopEnd}");

                byte[] key = reader.IsEncrypted
                    ? GHFsbCrypto.GenerateFsb4Key(
                        Path.GetFileName(path))
                    : Array.Empty<byte>();

                using var file = File.OpenRead(path);

                byte[] frame = new byte[frameSize];

                long invalidCount = 0;
                long zeroFilledCount = 0;

                for (long f = 0; f < frameCount; f++)
                {
                    for (int s = 0; s < streams; s++)
                    {
                        long offset =
                            reader.Header.DataOffset +
                            (f * streams + s) * frameSize;

                        file.Position = offset;
                        file.ReadExactly(frame);

                        if (key.Length > 0)
                        {
                            GHFsbCrypto.DecryptFsb4(
                                frame, key, offset);
                        }

                        bool valid =
                            GHMp3FrameReader.IsSupportedFrame(
                                frame);

                        bool allZero =
                            frame.All(b => b == 0);

                        if (!valid)
                        {
                            invalidCount++;

                            if (allZero)
                                zeroFilledCount++;

                            TestContext.Out.WriteLine(
                                $"INVALID: stream={s} " +
                                $"frame={f}/{frameCount - 1} " +
                                $"offset={offset} " +
                                $"allZero={allZero} " +
                                $"nonZeroBytes=" +
                                $"{frame.Count(b => b != 0)}");

                            if (invalidCount <= 16)
                            {
                                TestContext.Out.WriteLine(
                                    $"Full frame: " +
                                    Convert.ToHexString(frame));
                            }
                        }

                        if (f < 2 || f >= frameCount - 3)
                        {
                            TestContext.Out.WriteLine(
                                $"Boundary: stream={s} " +
                                $"frame={f} valid={valid} " +
                                $"header=" +
                                Convert.ToHexString(
                                    frame.AsSpan(0, 16)));
                        }
                    }
                }

                TestContext.Out.WriteLine(
                    $"Invalid frames: {invalidCount}");

                TestContext.Out.WriteLine(
                    $"Zero-filled frames: {zeroFilledCount}");

                TestContext.Out.WriteLine(
                    $"Data remainder: " +
                    $"{reader.Header.DataSize %
                        ((long)streams * frameSize)}");
            }
        }

		[Test]
		[Explicit]
		public void DiagnoseVariableBitratePreview()
		{
			string? directory =
				Environment.GetEnvironmentVariable(
					"YARG_TEST_GHWTDE_SONG");

			if (string.IsNullOrWhiteSpace(directory))
			{
				Assert.Ignore("Song directory not configured.");
				return;
			}

			string path = Directory.GetFiles(
				Path.Combine(directory, "Content", "MUSIC"),
				"*_preview.fsb.xen").Single();

			var reader = GHFsbReader.Open(path);

			byte[] data = new byte[
				checked((int)reader.Header.DataSize)];

			using (var file = File.OpenRead(path))
			{
				file.Position = reader.Header.DataOffset;
				file.ReadExactly(data);
			}

			if (reader.IsEncrypted)
			{
				byte[] key = GHFsbCrypto.GenerateFsb4Key(
					Path.GetFileName(path));

				GHFsbCrypto.DecryptFsb4(
					data, key, reader.Header.DataOffset);
			}

			int[] bitrates =
			{
				0, 32, 40, 48, 56, 64, 80, 96,
				112, 128, 160, 192, 224, 256, 320, 0
			};

			int[] sampleRates = { 44100, 48000, 32000 };

			var histogram =
				new System.Collections.Generic.Dictionary<int, int>();

			int offset = 0;
			int frames = 0;
			long samples = 0;

			while (offset + 4 <= data.Length)
			{
				byte b0 = data[offset];
				byte b1 = data[offset + 1];
				byte b2 = data[offset + 2];
				byte b3 = data[offset + 3];

				int version = (b1 >> 3) & 3;
				int layer = (b1 >> 1) & 3;
				int bitrateIndex = (b2 >> 4) & 15;
				int rateIndex = (b2 >> 2) & 3;
				int padding = (b2 >> 1) & 1;

				if (b0 != 0xFF ||
					(b1 & 0xE0) != 0xE0 ||
					version != 3 ||
					layer != 1 ||
					bitrateIndex == 0 ||
					bitrateIndex == 15 ||
					rateIndex == 3)
				{
					TestContext.Out.WriteLine(
						$"INVALID HEADER at offset {offset}: " +
						Convert.ToHexString(
							data.AsSpan(offset,
								Math.Min(32, data.Length - offset))));

					break;
				}

				int bitrate = bitrates[bitrateIndex];
				int sampleRate = sampleRates[rateIndex];

				int frameSize =
					144000 * bitrate / sampleRate + padding;

				if (offset + frameSize > data.Length)
				{
					TestContext.Out.WriteLine(
						$"TRUNCATED FRAME at offset {offset}: " +
						$"size={frameSize}");

					break;
				}

				histogram.TryGetValue(bitrate, out int count);
				histogram[bitrate] = count + 1;

				if (frames < 16)
				{
					TestContext.Out.WriteLine(
						$"Frame {frames}: offset={offset} " +
						$"bitrate={bitrate}kbps " +
						$"rate={sampleRate}Hz " +
						$"size={frameSize} " +
						$"padding={padding} " +
						$"mode={(b3 >> 6) & 3}");
				}

				offset += frameSize;
				frames++;
				samples += 1152;
			}

			TestContext.Out.WriteLine("\n=== RESULTS ===");

			foreach (var item in histogram.OrderBy(x => x.Key))
			{
				TestContext.Out.WriteLine(
					$"{item.Key} kbps: {item.Value} frames");
			}

			TestContext.Out.WriteLine($"Frames: {frames}");
			TestContext.Out.WriteLine($"Bytes consumed: {offset}");
			TestContext.Out.WriteLine($"Data size: {data.Length}");
			TestContext.Out.WriteLine(
				$"Remaining bytes: {data.Length - offset}");

			TestContext.Out.WriteLine($"Encoded samples: {samples}");
			TestContext.Out.WriteLine(
				$"Declared samples: {reader.Sample.SampleCount}");

			TestContext.Out.WriteLine(
				$"Duration at 48kHz: {samples / 48000.0:F6}s");

			if (offset < data.Length)
			{
				bool remainingZero =
					data.Skip(offset).All(b => b == 0);

				TestContext.Out.WriteLine(
					$"Remaining bytes all zero: {remainingZero}");
			}
		}
    }
}
