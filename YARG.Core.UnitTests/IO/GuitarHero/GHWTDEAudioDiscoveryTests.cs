using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Core.Audio;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTDEAudioDiscoveryTests
    {
        private string _directory = null!;
        private string _music = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "YargGhDiscovery-" + Guid.NewGuid().ToString("N"));
            _music = Path.Combine(_directory, "Content", "MUSIC");
            Directory.CreateDirectory(_music);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        private void Add(string name, int streams, int frames = 5) =>
            GHFsbTestData.Write(Path.Combine(_music, name), GHFsbTestData.Create(streams, frames));

        private void AddGameplay()
        {
            Add("sample_1.fsb.xen", 4);
            Add("sample_2.FSB.XEN", 3);
            Add("sample_3.fsb.xen", 2, 6);
        }

        [Test]
        public void DiscoverAudio_MapsAllStemsAndIndices()
        {
            AddGameplay();
            var sources = GHWTDEAudioLoader.DiscoverAudio(_directory);
            Assert.That(sources.Select(x => x.Stem).ToArray(), Is.EqualTo(new[] {
                SongStem.Drums1, SongStem.Drums2, SongStem.Drums3, SongStem.Drums4,
                SongStem.Guitar, SongStem.Bass, SongStem.Vocals, SongStem.Song, SongStem.Crowd }));
            Assert.That(sources.Select(x => x.StreamIndex).ToArray(), Is.EqualTo(new[] {0,1,2,3,0,1,2,0,1}));
            foreach (var source in sources)
            {
                using var stream = source.Open();
                using var output = new MemoryStream();
                stream.CopyTo(output);
                int frames = source.Stem == SongStem.Song || source.Stem == SongStem.Crowd ? 6 : 5;
                Assert.That(output.ToArray(), Is.EqualTo(GHFsbTestData.ExpectedStream(source.StreamIndex, frames)));
            }
            Assert.That(GHWTDEAudioLoader.GetDuration(_directory), Is.EqualTo(0.144).Within(1e-9));
        }

        [Test]
        public void DiscoverPreview_ReturnsNullWhenMissing()
        {
            AddGameplay();
            Assert.That(GHWTDEAudioLoader.DiscoverPreview(_directory), Is.Null);
        }

        [Test]
        public void DiscoverPreview_MapsDedicatedStream()
        {
            Add("sample_preview.fsb.xen", 1, 4);
            var preview = GHWTDEAudioLoader.DiscoverPreview(_directory);
            Assert.That(preview, Is.Not.Null);
            Assert.That(preview!.Stem, Is.EqualTo(SongStem.Preview));
            Assert.That(preview.StreamIndex, Is.Zero);
            Assert.That(preview.Duration, Is.EqualTo(0.096).Within(1e-9));
            using var stream = preview.Open();
            using var output = new MemoryStream();
            stream.CopyTo(output);
            Assert.That(output.ToArray(), Is.EqualTo(GHFsbTestData.ExpectedStream(0, 4)));
        }

        [Test]
        public void DiscoverAudio_RejectsMissingRequiredContainer()
        {
            Add("sample_1.fsb.xen", 4);
            Add("sample_2.fsb.xen", 3);
            Assert.Throws<FileNotFoundException>(() => GHWTDEAudioLoader.DiscoverAudio(_directory));
        }

        [Test]
        public void DiscoverAudio_RejectsDuplicateContainer()
        {
            AddGameplay();
            Add("other_1.fsb.xen", 4);
            Assert.Throws<InvalidDataException>(() => GHWTDEAudioLoader.DiscoverAudio(_directory));
        }

        [Test]
        public void DiscoverAudio_RejectsUnexpectedStreamCount()
        {
            Add("sample_1.fsb.xen", 3);
            Assert.Throws<NotSupportedException>(() => GHWTDEAudioLoader.DiscoverAudio(_directory));
        }

        [Test]
        public void DiscoverPreview_RejectsUnexpectedStreamCount()
        {
            Add("sample_preview.fsb.xen", 2);
            Assert.Throws<NotSupportedException>(() => GHWTDEAudioLoader.DiscoverPreview(_directory));
        }

        [Test]
        public void DiscoverAudio_RejectsMissingMusicDirectory()
        {
            Directory.Delete(_music);
            Assert.Throws<DirectoryNotFoundException>(() => GHWTDEAudioLoader.DiscoverAudio(_directory));
        }
    }
}
