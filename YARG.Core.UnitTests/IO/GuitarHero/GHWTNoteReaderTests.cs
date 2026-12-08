using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTNoteReaderTests
    {
        [TestCase(0x01, 0)]
        [TestCase(0x02, 1)]
        [TestCase(0x04, 2)]
        [TestCase(0x08, 3)]
        [TestCase(0x10, 4)]
        [TestCase(0x20, 5)]
        public void Read_DecodesFretMask(
            int mask, int fret)
        {
            int data = (mask << 16) | 100;

            var notes = GHWTNoteReader.Read(
                new[] { 500, data });

            var note = notes[0];

            bool[] frets =
            {
                note.Green,
                note.Red,
                note.Yellow,
                note.Blue,
                note.Orange,
                note.Open
            };

            Assert.That(note.Time, Is.EqualTo(500));
            Assert.That(note.Duration, Is.EqualTo(100));
            Assert.That(note.FretMask, Is.EqualTo(mask));

            for (int i = 0; i < frets.Length; i++)
            {
                Assert.That(frets[i], Is.EqualTo(i == fret));
            }
        }

        [Test]
        public void Read_DecodesHopo()
        {
            int data = 0x00410064;

            var notes = GHWTNoteReader.Read(
                new[] { 500, data });

            Assert.That(notes[0].IsHopo, Is.True);
            Assert.That(notes[0].Green, Is.True);
            Assert.That(notes[0].Duration, Is.EqualTo(100));
        }

        [Test]
        public void Read_DecodesChord()
        {
            int data = (0x05 << 16) | 250;

            var notes = GHWTNoteReader.Read(
                new[] { 1000, data });

            Assert.That(notes[0].Green, Is.True);
            Assert.That(notes[0].Yellow, Is.True);
            Assert.That(notes[0].Red, Is.False);
            Assert.That(notes[0].Duration, Is.EqualTo(250));
        }

        [Test]
        public void Read_PreservesAdditionalFlags()
        {
            uint data = (3u << 23) | (1u << 16) | 100u;

            var notes = GHWTNoteReader.Read(
                new[] { 500, unchecked((int)data) });

            Assert.That(notes[0].AdditionalFlags,
                Is.EqualTo(3u));

            Assert.That(notes[0].RawData,
                Is.EqualTo(data));
        }

        [Test]
        public void Read_RejectsIncompletePair()
        {
            Assert.Throws<InvalidDataException>(() =>
                GHWTNoteReader.Read(new[] { 100 }));
        }

        [Test]
        public void Read_RejectsUnorderedTimestamps()
        {
            Assert.Throws<InvalidDataException>(() =>
                GHWTNoteReader.Read(
                    new[] { 500, 0x10064, 100, 0x20064 }));
        }

        [Test]
        public void Read_HandlesEmptyArray()
        {
            Assert.That(
                GHWTNoteReader.Read(new int[0]),
                Is.Empty);
        }
    }
}