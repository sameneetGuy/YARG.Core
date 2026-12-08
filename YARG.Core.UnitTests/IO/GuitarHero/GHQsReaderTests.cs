using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHQsReaderTests
    {
        [Test]
        public void Parse_ReadsStrings()
        {
            const string input = """
                12345678 "Intro"
                ABCDEF01 "Guitar Solo"
                """;

            using var reader = new StringReader(input);

            var strings = GHQsReader.Parse(reader);

            Assert.That(strings.Count, Is.EqualTo(2));

            Assert.That(strings[0x12345678u],
                Is.EqualTo("Intro"));

            Assert.That(strings[0xABCDEF01u],
                Is.EqualTo("Guitar Solo"));
        }

        [Test]
        public void Parse_PreservesLyricMarkers()
        {
            const string input = """
                9e697692 "\L=a"
                """;

            using var reader = new StringReader(input);

            var strings = GHQsReader.Parse(reader);

            Assert.That(strings[0x9E697692u],
                Is.EqualTo(@"\L=a"));
        }

        [Test]
        public void Parse_IgnoresInvalidLines()
        {
            const string input = """
                invalid line
                12345678 "Verse"

                """;

            using var reader = new StringReader(input);

            var strings = GHQsReader.Parse(reader);

            Assert.That(strings.Count, Is.EqualTo(1));

            Assert.That(strings[0x12345678u],
                Is.EqualTo("Verse"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Read_SupportsUtf16(bool bigEndian)
        {
            const string input =
                "12345678 \"Guitar Solo\"";

            var encoding = new UnicodeEncoding(
                bigEndian, true);

            byte[] data = encoding.GetPreamble()
                .Concat(encoding.GetBytes(input))
                .ToArray();

            var strings = GHQsReader.Read(data);

            Assert.That(strings[0x12345678u],
                Is.EqualTo("Guitar Solo"));
        }

        [Test]
        public void Parse_PreservesUnicodeCharacters()
        {
            const string input = """
                12345678 "Introdução"
                """;

            using var reader = new StringReader(input);

            var strings = GHQsReader.Parse(reader);

            Assert.That(strings[0x12345678u],
                Is.EqualTo("Introdução"));
        }

		[Test]
		public void Read_AcceptsEmptyUtf16Qs()
		{
			byte[] data =
			{
				0xFF, 0xFE,
				0x0A, 0x00,
				0x0A, 0x00
			};

			var strings = GHQsReader.Read(data);

			Assert.That(strings, Is.Empty);
		}
    }
}