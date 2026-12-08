using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Core.Audio;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTDEAudioRegressionTests
    {
        [Test]
        public void ValidateRealWTDEAudioPackage()
        {
            string? directory = Environment.GetEnvironmentVariable("YARG_TEST_GHWTDE_SONG");
            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore("GHWTDE test song directory not configured.");
                return;
            }

            var gameplay = GHWTDEAudioLoader.DiscoverAudio(directory);
            SongStem[] expected =
            {
                SongStem.Drums1, SongStem.Drums2, SongStem.Drums3,
                SongStem.Drums4, SongStem.Guitar, SongStem.Bass,
                SongStem.Vocals, SongStem.Song, SongStem.Crowd
            };
            Assert.That(gameplay.Select(s => s.Stem).ToArray(), Is.EqualTo(expected));
            var preview = GHWTDEAudioLoader.DiscoverPreview(directory);
            var sources = gameplay.ToList();
            if (preview != null)
            {
                Assert.That(preview.Stem, Is.EqualTo(SongStem.Preview));
                Assert.That(preview.StreamIndex, Is.Zero);
                sources.Add(preview);
            }
            else
            {
                TestContext.Out.WriteLine("Dedicated preview absent (optional). Fallback playback not tested here.");
            }

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var buffer = new byte[8192];
            long totalBytes = 0, totalFrames = 0;
            foreach (var source in sources)
            {
                var reader = source.Reader;
                paths.Add(reader.FilePath);
                TestContext.Out.WriteLine(FormattableString.Invariant(
                    $"{source.Stem}: {Path.GetFileName(reader.FilePath)} | stream={source.StreamIndex} | encrypted={reader.IsEncrypted} | duration={source.Duration:F6}s"));
                using var stream = source.Open();
                Assert.That(stream.CanRead && stream.CanSeek && !stream.CanWrite, Is.True);
                Assert.That(stream.Position, Is.Zero);
                Assert.That(stream.Length, Is.GreaterThan(0));

                long streamFrames;

                if (stream is GHFsbSingleAudioStream singleStream)
                {
                    streamFrames = singleStream.FrameCount;
                }
                else
                {
                    Assert.That(
                        stream.Length % GHMp3FrameReader.FrameSize,
                        Is.Zero);

                    streamFrames =
                        stream.Length / GHMp3FrameReader.FrameSize;
                }

                Assert.That(streamFrames, Is.GreaterThan(0));

                long encodedSamples =
                    streamFrames * GHMp3FrameReader.SamplesPerFrame;

                long declaredSamples = reader.Sample.SampleCount;

                TestContext.Out.WriteLine(
                    $"Declared samples: {declaredSamples} | " +
                    $"Encoded samples: {encodedSamples} | " +
                    $"Difference: {encodedSamples - declaredSamples}");

                Assert.That(reader.Sample.SampleRate, Is.EqualTo(48000u));

                // Keep a reference slice from a sequential read, including a frame boundary
                // when the stream is long enough. Single-stream headers are validated at open;
                // interleaved headers are validated during reads.
                int prefixLength = (int)Math.Min(stream.Length, 2048L);
                var prefix = new byte[prefixLength];
                stream.ReadExactly(prefix);
                long bytes = prefixLength;
                int count;
                while ((count = stream.Read(buffer, 0, buffer.Length)) != 0)
                    bytes += count;
                Assert.That(bytes, Is.EqualTo(stream.Length));
                Assert.That(stream.Position, Is.EqualTo(stream.Length));
                Assert.That(stream.ReadByte(), Is.EqualTo(-1));

                int sliceLength = Math.Min(1024, prefixLength);
                int seekPosition = Math.Min(1001, prefixLength - sliceLength);
                var actual = new byte[sliceLength];
                Assert.That(stream.Seek(seekPosition, SeekOrigin.Begin), Is.EqualTo(seekPosition));
                stream.ReadExactly(actual);
                Assert.That(actual, Is.EqualTo(prefix.AsSpan(seekPosition, sliceLength).ToArray()));
                if (stream is GHFsbSingleAudioStream)
                {
                    // Walk the actual MP3 frame boundaries, independently of FrameCount.
                    stream.Seek(0, SeekOrigin.Begin);
                    long parsedFrames = 0;
                    long lastFrameOffset = 0;
                    int lastFrameSize = 0;

                    while (stream.Position < stream.Length)
                    {
                        lastFrameOffset = stream.Position;
                        stream.ReadExactly(buffer.AsSpan(0, 4));
                        Assert.That(GHMp3FrameReader.TryGetFrameSize(
                            buffer.AsSpan(0, 4), out int frameSize), Is.True);
                        Assert.That(frameSize, Is.GreaterThanOrEqualTo(4));
                        Assert.That((long)frameSize - 4,
                            Is.LessThanOrEqualTo(stream.Length - stream.Position));
                        stream.ReadExactly(buffer.AsSpan(4, frameSize - 4));
                        lastFrameSize = frameSize;
                        parsedFrames++;
                    }

                    Assert.That(parsedFrames, Is.EqualTo(streamFrames));
                    var lastFrame = buffer.AsSpan(0, lastFrameSize).ToArray();
                    Assert.That(stream.Seek(-lastFrameSize, SeekOrigin.End),
                        Is.EqualTo(lastFrameOffset));
                    stream.ReadExactly(buffer.AsSpan(0, lastFrameSize));
                    Assert.That(buffer.AsSpan(0, lastFrameSize).ToArray(),
                        Is.EqualTo(lastFrame));
                }
                else
                {
                    int frameSize = GHMp3FrameReader.FrameSize;
                    Assert.That(stream.Seek(-frameSize, SeekOrigin.End),
                        Is.EqualTo(stream.Length - frameSize));
                    stream.ReadExactly(buffer.AsSpan(0, frameSize));
                    Assert.That(GHMp3FrameReader.IsSupportedFrame(
                        buffer.AsSpan(0, frameSize)), Is.True);
                }

                Assert.That(stream.Position, Is.EqualTo(stream.Length));
                Assert.That(stream.ReadByte(), Is.EqualTo(-1));
                totalBytes += bytes;
                totalFrames += streamFrames;
            }

            // Read-only exclusive open: no modification of original game data.
            foreach (string path in paths)
            {
                using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.That(exclusive.Length, Is.GreaterThan(0));
            }

            string musicDirectory = Path.Combine(directory, "Content", "MUSIC");
            var extras = Directory.EnumerateFiles(musicDirectory)
                .Where(p => p.EndsWith(".fsb.xen", StringComparison.OrdinalIgnoreCase) && !paths.Contains(p))
                .ToArray();
            foreach (string extra in extras)
                TestContext.Out.WriteLine($"Unmapped container (not validated): {Path.GetFileName(extra)}");

            double duration = gameplay.Max(s => s.Duration);
            Assert.That(GHWTDEAudioLoader.GetDuration(directory), Is.EqualTo(duration));
            double spread = duration - gameplay.Min(s => s.Duration);
            TestContext.Out.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "GH_AUDIO_METRICS containers={0} gameplay={1} preview={2} bytes={3} frames={4} duration={5:F6} spread={6:F6} previewDuration={7:F6} extras={8}",
                paths.Count, gameplay.Count, preview == null ? 0 : 1, totalBytes, totalFrames,
                duration, spread, preview?.Duration ?? 0, extras.Length));
        }
    }
}
