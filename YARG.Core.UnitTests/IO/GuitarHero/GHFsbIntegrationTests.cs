using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Buffers.Binary;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHFsbIntegrationTests
    {
        [Test]
        public void InspectRealWTDEAudioFiles()
        {
            string? directory = Environment.GetEnvironmentVariable(
                "YARG_TEST_GHWTDE_SONG");

            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore(
                    "GHWTDE test song directory not configured.");
                return;
            }

            string musicDirectory = Path.Combine(
                directory, "Content", "MUSIC");

            Assert.That(
                Directory.Exists(musicDirectory),
                Is.True);

            var files = Directory.GetFiles(
                musicDirectory, "*.fsb.xen")
                .OrderBy(path => path)
                .ToArray();

            Assert.That(files, Is.Not.Empty);

            foreach (string path in files)
            {
                InspectFile(path);
            }
        }

		[Test]
		public void ReadRealWTDEFsbMetadata()
		{
			string? directory = Environment.GetEnvironmentVariable(
				"YARG_TEST_GHWTDE_SONG");

			if (string.IsNullOrWhiteSpace(directory))
			{
				Assert.Ignore(
					"GHWTDE test song directory not configured.");
				return;
			}

			string musicDirectory = Path.Combine(
				directory, "Content", "MUSIC");

			var files = Directory.GetFiles(
				musicDirectory, "*.fsb.xen")
				.OrderBy(path => path)
				.ToArray();

			Assert.That(files, Is.Not.Empty);

			foreach (string path in files)
			{
				var reader = GHFsbReader.Open(path);

				var header = reader.Header;
				var sample = reader.Sample;

				Assert.That(header.Version,
					Is.EqualTo(0x00040000u));

				Assert.That(header.EntryCount,
					Is.EqualTo(1u));

				Assert.That(sample.Channels,
					Is.GreaterThan(0));

				Assert.That(sample.StreamCount,
					Is.GreaterThan(0));

				Assert.That(sample.Duration,
					Is.GreaterThan(0));

				Assert.That(sample.IsXma, Is.False);

				TestContext.Out.WriteLine(
					$"=== {Path.GetFileName(path)} ===");

				TestContext.Out.WriteLine(
					$"Encrypted: {reader.IsEncrypted}");

				TestContext.Out.WriteLine(
					$"Name: {sample.Name}");

				TestContext.Out.WriteLine(
					$"Channels: {sample.Channels}");

				TestContext.Out.WriteLine(
					$"Streams: {sample.StreamCount}");

				TestContext.Out.WriteLine(
					$"Sample rate: {sample.SampleRate}");

				TestContext.Out.WriteLine(
					$"Samples: {sample.SampleCount}");

				TestContext.Out.WriteLine(
					$"Duration: {sample.Duration:F6}s");

				TestContext.Out.WriteLine(
					$"Data offset: {header.DataOffset}");

				TestContext.Out.WriteLine(
					$"Data size: {header.DataSize}");
			}
		}

		[Test]
		public void ReadAllRealWTDEAudioStreams()
		{
			string? directory = Environment.GetEnvironmentVariable(
				"YARG_TEST_GHWTDE_SONG");

			if (string.IsNullOrWhiteSpace(directory))
			{
				Assert.Ignore(
					"GHWTDE test song directory not configured.");
				return;
			}

			string musicDirectory = Path.Combine(
				directory, "Content", "MUSIC");

			var files = Directory.GetFiles(
				musicDirectory, "*.fsb.xen")
				.OrderBy(path => path)
				.ToArray();

			Assert.That(files, Is.Not.Empty);

			byte[] buffer = new byte[8192];
			byte[] expected = new byte[1024];
			byte[] actual = new byte[1024];

			long totalBytes = 0;
			long totalFrames = 0;
			int totalStreams = 0;

			foreach (string path in files)
			{
				var reader = GHFsbReader.Open(path);

				TestContext.Out.WriteLine(
					$"=== {Path.GetFileName(path)} ===");

				for (int i = 0;
					i < reader.Sample.StreamCount;
					i++)
				{
					using var audio =
						reader.OpenAudioStream(i);

					long bytesRead = 0;
					int count;

					while ((count = audio.Read(
						buffer, 0, buffer.Length)) > 0)
					{
						bytesRead += count;
					}

					Assert.That(bytesRead,
						Is.EqualTo(audio.Length));

					Assert.That(audio.Position,
						Is.EqualTo(audio.Length));

					Assert.That(audio.Read(
						buffer, 0, buffer.Length),
						Is.EqualTo(0));

					long frames;
                    if (audio is GHFsbSingleAudioStream single)
                    {
                        frames = single.FrameCount;
                    }
                    else
                    {
                        Assert.That(bytesRead % 384, Is.Zero);
                        frames = bytesRead / 384;
                    }
                    Assert.That(frames, Is.GreaterThan(0));
                    TestContext.Out.WriteLine($"Declared samples: {reader.Sample.SampleCount}; encoded samples: {frames * 1152}");

                    // Test a seek that starts in the middle
					// of an MP3 frame.
					long seekPosition =
						Math.Min(1001, audio.Length - 1024);

					Assert.That(seekPosition,
						Is.GreaterThanOrEqualTo(0));

					audio.Seek(0, SeekOrigin.Begin);

					byte[] prefix =
						new byte[(int)seekPosition + 1024];

					audio.ReadExactly(prefix);

					Array.Copy(
						prefix,
						(int)seekPosition,
						expected,
						0,
						expected.Length);

					audio.Seek(
						seekPosition,
						SeekOrigin.Begin);

					audio.ReadExactly(actual);

					Assert.That(actual,
						Is.EqualTo(expected));

					// Verify seeking relative to the end without assuming a VBR frame boundary.
                    int tailSize = (int)Math.Min(384, audio.Length);
                    audio.Seek(audio.Length - tailSize, SeekOrigin.Begin);
                    var tail = new byte[tailSize];
                    audio.ReadExactly(tail);
                    audio.Seek(-tailSize, SeekOrigin.End);
                    audio.ReadExactly(buffer.AsSpan(0, tailSize));
                    Assert.That(buffer.AsSpan(0, tailSize).ToArray(), Is.EqualTo(tail));
                    if (audio is not GHFsbSingleAudioStream)
                        Assert.That(GHMp3FrameReader.IsSupportedFrame(tail), Is.True);

                    Assert.That(audio.Position,
						Is.EqualTo(audio.Length));

					totalBytes += bytesRead;
					totalFrames += frames;
					totalStreams++;

					TestContext.Out.WriteLine(
						$"Stream {i}: " +
						$"{bytesRead} bytes | " +
						$"{frames} frames | " +
						$"Seek OK");
				}
			}

			TestContext.Out.WriteLine(
				"=== AUDIO VALIDATION SUMMARY ===");

			TestContext.Out.WriteLine(
				$"Files: {files.Length}");

			TestContext.Out.WriteLine(
				$"Streams: {totalStreams}");

			TestContext.Out.WriteLine(
				$"Bytes: {totalBytes}");

			TestContext.Out.WriteLine(
				$"Frames: {totalFrames}");
		}

		[Test]
		[Explicit]
		public void ExportRealWTDEAudioStreamsForListening()
		{
			string? directory = Environment.GetEnvironmentVariable(
				"YARG_TEST_GHWTDE_SONG");

			if (string.IsNullOrWhiteSpace(directory))
			{
				Assert.Ignore("GHWTDE test song directory not configured.");
				return;
			}

			string? outputDirectory =
				Environment.GetEnvironmentVariable(
					"YARG_TEST_GHWTDE_AUDIO_OUTPUT");

			if (string.IsNullOrWhiteSpace(outputDirectory))
			{
				Assert.Ignore("Audio output directory not configured.");
				return;
			}

			string musicDirectory = Path.Combine(
				directory, "Content", "MUSIC");

			Directory.CreateDirectory(outputDirectory);

			var files = Directory.GetFiles(
				musicDirectory, "*.fsb.xen")
				.OrderBy(path => path)
				.ToArray();

			Assert.That(files, Is.Not.Empty);

			foreach (string path in files)
			{
				var reader = GHFsbReader.Open(path);

				string name = Path.GetFileName(path);

				name = name.Substring(
					0, name.Length - ".fsb.xen".Length);

				for (int i = 0;
					i < reader.Sample.StreamCount;
					i++)
				{
					string outputPath = Path.Combine(
						outputDirectory,
						$"{name}_stream{i}.mp3");

					using var audio =
						reader.OpenAudioStream(i);

					using var output = new FileStream(
						outputPath,
						FileMode.CreateNew,
						FileAccess.Write);

					audio.CopyTo(output);

					Assert.That(
						output.Length,
						Is.EqualTo(audio.Length));

					TestContext.Out.WriteLine(
						$"Exported: {outputPath}");

					TestContext.Out.WriteLine(
						$"Size: {output.Length} bytes");
				}
			}
		}

        private static void InspectFile(string path)
        {
            using var stream = File.OpenRead(path);

            string fileName = Path.GetFileName(path);

            TestContext.Out.WriteLine("");
            TestContext.Out.WriteLine(
                $"=== {fileName} ===");

            TestContext.Out.WriteLine(
                $"File size: {stream.Length} bytes");

            byte[] header = new byte[48];

            stream.ReadExactly(header);

            var key = GHFsbCrypto.GenerateFsb4Key(fileName);

            bool encrypted = Encoding.ASCII.GetString(header, 0, 4) != "FSB4";
            if (encrypted)
                GHFsbCrypto.DecryptFsb4(header, key);

            string magic = Encoding.ASCII.GetString(
                header, 0, 4);

            uint entryCount = ReadUInt32(header, 4);
            uint headersSize = ReadUInt32(header, 8);
            uint dataSize = ReadUInt32(header, 12);
            uint version = ReadUInt32(header, 16);
            uint flags = ReadUInt32(header, 20);

            long dataOffset = 48L + headersSize;

            TestContext.Out.WriteLine(
                $"Magic: {magic}");

            TestContext.Out.WriteLine(
                $"Key length: {key.Length}");

            TestContext.Out.WriteLine(
                $"Entry count: {entryCount}");

            TestContext.Out.WriteLine(
                $"Headers size: {headersSize}");

            TestContext.Out.WriteLine(
                $"Data size: {dataSize}");

            TestContext.Out.WriteLine(
                $"Version: 0x{version:X8}");

            TestContext.Out.WriteLine(
                $"Flags: 0x{flags:X8}");

            TestContext.Out.WriteLine(
                $"Data offset: {dataOffset}");

            TestContext.Out.WriteLine(
                $"Expected file size: {dataOffset + dataSize}");

            TestContext.Out.WriteLine(
                $"Size difference: " +
                $"{stream.Length - (dataOffset + dataSize)}");

            Assert.That(magic, Is.EqualTo("FSB4"));

            Assert.That(entryCount, Is.GreaterThan(0u));

            Assert.That(headersSize,
                Is.GreaterThanOrEqualTo(80u));

            Assert.That(dataOffset,
                Is.LessThanOrEqualTo(stream.Length));

            byte[] sampleHeader = new byte[80];

            stream.ReadExactly(sampleHeader);

            if (encrypted)
                GHFsbCrypto.DecryptFsb4(sampleHeader, key, 48);

            ushort sampleHeaderSize =
                ReadUInt16(sampleHeader, 0);

            string sampleName = Encoding.ASCII
                .GetString(sampleHeader, 2, 30)
                .TrimEnd('\0');

            uint sampleCount =
                ReadUInt32(sampleHeader, 32);

            uint sampleDataSize =
                ReadUInt32(sampleHeader, 36);

            uint loopStart =
                ReadUInt32(sampleHeader, 40);

            uint loopEnd =
                ReadUInt32(sampleHeader, 44);

            uint mode =
                ReadUInt32(sampleHeader, 48);

            uint sampleRate =
                ReadUInt32(sampleHeader, 52);

            ushort channels =
                ReadUInt16(sampleHeader, 62);

            TestContext.Out.WriteLine(
                "--- SAMPLE HEADER ---");

            TestContext.Out.WriteLine(
                $"Header size: {sampleHeaderSize}");

            TestContext.Out.WriteLine(
                $"Name: {sampleName}");

            TestContext.Out.WriteLine(
                $"Samples: {sampleCount}");

            TestContext.Out.WriteLine(
                $"Compressed size: {sampleDataSize}");

            TestContext.Out.WriteLine(
                $"Loop start: {loopStart}");

            TestContext.Out.WriteLine(
                $"Loop end: {loopEnd}");

            TestContext.Out.WriteLine(
                $"Mode: 0x{mode:X8}");

            TestContext.Out.WriteLine(
                $"Sample rate: {sampleRate}");

            TestContext.Out.WriteLine(
                $"Channels: {channels}");

            if (sampleRate > 0)
            {
                double duration =
                    (double)sampleCount / sampleRate;

                TestContext.Out.WriteLine(
                    $"Duration: {duration:F6} seconds");
            }

            TestContext.Out.WriteLine(
                $"XMA flag: {(mode & 0x01000000u) != 0}");

            TestContext.Out.WriteLine(
                "--- AUDIO DATA ---");

            stream.Position = dataOffset;

            int bytesToRead = (int)Math.Min(
                4096L, stream.Length - dataOffset);

            byte[] audio = new byte[bytesToRead];

            stream.ReadExactly(audio);

            if (encrypted)
                GHFsbCrypto.DecryptFsb4(audio, key, dataOffset);

            TestContext.Out.WriteLine(
                $"First bytes: {Convert.ToHexString(
                    audio.AsSpan(
                        0, Math.Min(32, audio.Length)))}");

            TestContext.Out.WriteLine(
                "--- MP3 FRAME CANDIDATES ---");

            int framesFound = 0;

            for (int i = 0; i + 4 <= audio.Length; i++)
            {
                bool sync =
                    audio[i] == 0xFF &&
                    (audio[i + 1] & 0xE0) == 0xE0;

                if (!sync)
                {
                    continue;
                }

                int versionBits =
                    (audio[i + 1] >> 3) & 3;

                int layerBits =
                    (audio[i + 1] >> 1) & 3;

                int bitrateIndex =
                    (audio[i + 2] >> 4) & 15;

                int sampleRateIndex =
                    (audio[i + 2] >> 2) & 3;

                bool valid =
                    versionBits == 3 &&
                    layerBits == 1 &&
                    bitrateIndex > 0 &&
                    bitrateIndex < 15 &&
                    sampleRateIndex < 3;

                if (!valid)
                {
                    continue;
                }

                TestContext.Out.WriteLine(
                    $"Offset: {i} | " +
                    $"Header: {Convert.ToHexString(
                        audio.AsSpan(i, 4))}");

                framesFound++;
            }

            TestContext.Out.WriteLine(
                $"Frame candidates: {framesFound}");

            TestContext.Out.WriteLine(
                "--- 384 BYTE FRAME POSITIONS ---");

            for (int i = 0; i + 4 <= audio.Length; i += 384)
            {
                TestContext.Out.WriteLine(
                    $"Offset: {i} | " +
                    $"Header: {Convert.ToHexString(
                        audio.AsSpan(i, 4))}");
            }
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
    }
}
