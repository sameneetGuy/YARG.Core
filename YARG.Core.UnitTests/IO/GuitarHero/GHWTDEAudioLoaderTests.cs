using System;
using System.Linq;
using NUnit.Framework;
using YARG.Core.Audio;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTDEAudioLoaderTests
    {
        private static string GetSongDirectory()
        {
            string? directory =
                Environment.GetEnvironmentVariable(
                    "YARG_TEST_GHWTDE_SONG");

            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore(
                    "GHWTDE test song directory " +
                    "not configured.");
            }

            return directory!;
        }

        [Test]
        public void DiscoverRealWTDEAudio()
        {
            var sources =
                GHWTDEAudioLoader.DiscoverAudio(
                    GetSongDirectory());

            SongStem[] expected =
            {
                SongStem.Drums1,
                SongStem.Drums2,
                SongStem.Drums3,
                SongStem.Drums4,
                SongStem.Guitar,
                SongStem.Bass,
                SongStem.Vocals,
                SongStem.Song,
                SongStem.Crowd
            };

            Assert.That(sources.Count,
                Is.EqualTo(9));

            Assert.That(
                sources.Select(x => x.Stem).ToArray(),
                Is.EqualTo(expected));

            foreach (var source in sources)
            {
                Assert.That(source.Duration,
                    Is.GreaterThan(0));

                TestContext.Out.WriteLine(
                    $"{source.Stem}: " +
                    $"{source.Reader.FilePath} | " +
                    $"Stream {source.StreamIndex} | " +
                    $"{source.Duration:F6}s");
            }
        }

        [Test]
        public void OpenAllDiscoveredAudioSources()
        {
            var sources =
                GHWTDEAudioLoader.DiscoverAudio(
                    GetSongDirectory());

            Assert.That(sources.Count,
                Is.EqualTo(9));

            byte[] header = new byte[4];

            foreach (var source in sources)
            {
                using var stream = source.Open();

                Assert.That(stream.CanRead, Is.True);
                Assert.That(stream.CanSeek, Is.True);
                Assert.That(stream.CanWrite, Is.False);
                Assert.That(stream.Position, Is.Zero);

                stream.ReadExactly(header);

                Assert.That(
                    GHMp3FrameReader.IsSupportedFrame(
                        header),
                    Is.True);

                TestContext.Out.WriteLine(
                    $"{source.Stem}: " +
                    $"{stream.Length} bytes | " +
                    $"Header {Convert.ToHexString(header)}");
            }
        }

        [Test]
        public void DiscoverRealWTDEPreview()
        {
            var preview =
                GHWTDEAudioLoader.DiscoverPreview(
                    GetSongDirectory());

            Assert.That(preview, Is.Not.Null);

            Assert.That(preview!.Stem,
                Is.EqualTo(SongStem.Preview));

            Assert.That(preview.StreamIndex,
                Is.Zero);

            Assert.That(preview.Duration,
                Is.GreaterThan(0));

            using var stream = preview.Open();

            byte[] header = new byte[4];

            stream.ReadExactly(header);

            Assert.That(
                GHMp3FrameReader.TryGetFrameSize(
                    header, out _),
                Is.True);

            TestContext.Out.WriteLine(
                $"Preview: {preview.Duration:F6}s");
        }

        [Test]
        public void GetRealWTDEAudioDuration()
        {
            string directory = GetSongDirectory();

            double duration =
                GHWTDEAudioLoader.GetDuration(directory);

            var sources =
                GHWTDEAudioLoader.DiscoverAudio(
                    directory);

            Assert.That(duration,
                Is.GreaterThan(0));

            Assert.That(duration,
                Is.EqualTo(
                    sources.Max(x => x.Duration)));

            TestContext.Out.WriteLine(
                $"Song duration: {duration:F6}s");
        }
    }
}
