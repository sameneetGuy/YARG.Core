using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTDEIniReaderTests
    {
        [Test]
        public void Parse_ValidWTDEMetadata()
        {
            const string ini = """
                [ModInfo]
                Name=Test Song
                Author=Test Author
                Version=1.0

                [SongInfo]
                Checksum=testsong
                Title=Test Song
                Artist=Test Artist
                Year=2008
                OriginalArtist=1
                Singer=male
                Genre=Rock
                Volume=-0.7
                GameCategory=ghm
                """;

            using var reader = new StringReader(ini);

            var metadata = GHWTDEIniReader.Parse(reader);

            Assert.That(metadata, Is.Not.Null);

            Assert.Multiple(() =>
            {
                Assert.That(metadata!.Checksum,
                    Is.EqualTo("testsong"));

                Assert.That(metadata.Title,
                    Is.EqualTo("Test Song"));

                Assert.That(metadata.Artist,
                    Is.EqualTo("Test Artist"));

                Assert.That(metadata.Year,
                    Is.EqualTo("2008"));

                Assert.That(metadata.Genre,
                    Is.EqualTo("Rock"));

                Assert.That(metadata.Singer,
                    Is.EqualTo("male"));

                Assert.That(metadata.GameCategory,
                    Is.EqualTo("ghm"));

                Assert.That(metadata.ModAuthor,
                    Is.EqualTo("Test Author"));

                Assert.That(metadata.IsOriginalArtist,
                    Is.True);

                Assert.That(metadata.Volume,
                    Is.EqualTo(-0.7f).Within(0.0001f));
            });
        }

        [Test]
        public void Parse_RejectsCloneHeroIni()
        {
            const string ini = """
                [song]
                name=Test Song
                artist=Test Artist
                """;

            using var reader = new StringReader(ini);

            Assert.That(
                GHWTDEIniReader.Parse(reader),
                Is.Null);
        }

        [Test]
        public void Parse_RejectsMissingChecksum()
        {
            const string ini = """
                [SongInfo]
                Title=Test Song
                Artist=Test Artist
                """;

            using var reader = new StringReader(ini);

            Assert.That(
                GHWTDEIniReader.Parse(reader),
                Is.Null);
        }

        [Test]
        public void Parse_HandlesCaseInsensitiveKeys()
        {
            const string ini = """
                [SONGINFO]
                checksum=testsong
                TITLE=Test Song
                ArTiSt=Test Artist
                """;

            using var reader = new StringReader(ini);

            var metadata = GHWTDEIniReader.Parse(reader);

            Assert.That(metadata, Is.Not.Null);
            Assert.That(metadata!.Title,
                Is.EqualTo("Test Song"));
            Assert.That(metadata.Artist,
                Is.EqualTo("Test Artist"));
        }
    }
}