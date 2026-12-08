
using System;
using NUnit.Framework;
using YARG.Core.Song;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    [TestFixture]
    public class GHWTDEEntryTests
    {
        [Test]
        public void CreateAllNightmareLongEntry()
        {
            string? directory =
                Environment.GetEnvironmentVariable(
                    "YARG_TEST_GHWTDE_SONG");

            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore("Song directory not configured.");
                return;
            }

            var entry = GHWTDEEntry.Create(directory);

            Assert.That(entry.SubType,
                Is.EqualTo(EntryType.GHWTDE));

            Assert.That(entry.Name.ToString(),
                Is.EqualTo("All Nightmare Long"));

            Assert.That(entry.Artist.ToString(),
                Is.EqualTo("Metallica"));

            Assert.That(entry.YearAsNumber,
                Is.EqualTo(2008));

            Assert.That(entry.SongLengthMilliseconds,
                Is.EqualTo(483120));

            Assert.That(
                entry.HasInstrument(Instrument.FiveFretGuitar),
                Is.True);

            Assert.That(
                entry[Instrument.FiveFretGuitar][Difficulty.Expert],
                Is.True);

            Assert.That(
                entry[Instrument.FiveFretGuitar][Difficulty.Hard],
                Is.False);

            Assert.That(
                entry.HasInstrument(Instrument.FiveFretBass),
                Is.False);

            Assert.That(entry.LoadChart(), Is.Not.Null);

            var secondEntry = GHWTDEEntry.Create(directory);

            Assert.That(secondEntry.Hash,
                Is.EqualTo(entry.Hash));

            TestContext.Out.WriteLine(
                $"Song: {entry.Name}");

            TestContext.Out.WriteLine(
                $"Artist: {entry.Artist}");

            TestContext.Out.WriteLine(
                $"Duration: {entry.SongLengthSeconds}s");

            TestContext.Out.WriteLine(
                $"Hash: {entry.Hash}");

            TestContext.Out.WriteLine(
                $"Source: {entry.Source}");
        }
    }
}
