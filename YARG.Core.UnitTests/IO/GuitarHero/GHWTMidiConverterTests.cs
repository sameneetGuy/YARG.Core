
using System.Linq;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTMidiConverterTests
    {
        private static GHTempoMap CreateTempoMap()
        {
            return new GHTempoMap(
                new[] { 0, 500, 1000, 1500, 2000 });
        }

        private static MidiFile ConvertNotes(
            params GHWTNote[] notes)
        {
            return GHWTMidiConverter.Convert(
                CreateTempoMap(),
                notes,
                new[]
                {
                    new[] { 0, 4, 4 }
                });
        }

        [Test]
        public void Convert_CreatesTwoTracks()
        {
            var midi = ConvertNotes();

            Assert.That(
                midi.GetTrackChunks().Count(),
                Is.EqualTo(2));
        }

        [Test]
        public void Convert_PreservesResolution()
        {
            var midi = ConvertNotes();

            var division =
                (TicksPerQuarterNoteTimeDivision)
                midi.TimeDivision;

            Assert.That(
                division.TicksPerQuarterNote,
                Is.EqualTo(480));
        }

        [Test]
        public void Convert_CreatesGuitarTrack()
        {
            var midi = ConvertNotes();

            var guitarTrack =
                midi.GetTrackChunks().Last();

            var name = guitarTrack.Events
                .OfType<SequenceTrackNameEvent>()
                .First();

            Assert.That(
                name.Text,
                Is.EqualTo("PART GUITAR"));
        }

        [TestCase(0x01u, 96)]
        [TestCase(0x02u, 97)]
        [TestCase(0x04u, 98)]
        [TestCase(0x08u, 99)]
        [TestCase(0x10u, 100)]
        [TestCase(0x20u, 95)]
        public void Convert_MapsFretToMidiNote(
            uint mask, int expected)
        {
            var note = new GHWTNote(
                500,
                (mask << 16) | 250u);

            var midi = ConvertNotes(note);

            var result = midi.GetNotes().Single();

            Assert.That(
                (int)result.NoteNumber,
                Is.EqualTo(expected));
        }

        [Test]
        public void Convert_PreservesNoteTiming()
        {
            var note = new GHWTNote(
                500, 0x000100FAu);

            var midi = ConvertNotes(note);

            var result = midi.GetNotes().Single();

            Assert.That(result.Time, Is.EqualTo(480));
            Assert.That(result.Length, Is.EqualTo(240));
        }

        [Test]
        public void Convert_ExpandsChord()
        {
            var note = new GHWTNote(
                500, 0x000500FAu);

            var midi = ConvertNotes(note);

            var notes = midi.GetNotes().ToArray();

            Assert.That(notes.Length, Is.EqualTo(2));

            Assert.That(
                notes.Select(n => (int)n.NoteNumber),
                Is.EquivalentTo(new[] { 96, 98 }));

            Assert.That(
                notes.All(n => n.Time == 480),
                Is.True);
        }

        [Test]
        public void Convert_PreservesOverlappingSustains()
        {
            var first = new GHWTNote(
                0, 0x000103E8u);

            var second = new GHWTNote(
                500, 0x000200FAu);

            var midi = ConvertNotes(first, second);

            var notes = midi.GetNotes()
                .OrderBy(n => n.Time)
                .ToArray();

            Assert.That(notes.Length, Is.EqualTo(2));

            Assert.That(notes[0].Length, Is.EqualTo(960));
            Assert.That(notes[1].Time, Is.EqualTo(480));
        }

        [Test]
        public void Convert_CreatesTempoEvents()
        {
            var map = new GHTempoMap(
                new[] { 0, 500, 1000, 1400 });

            var midi = GHWTMidiConverter.Convert(
                map,
                new GHWTNote[0],
                new int[0][]);

            var tempos = midi.GetTrackChunks()
                .First()
                .Events
                .OfType<SetTempoEvent>()
                .ToArray();

            Assert.That(tempos.Length, Is.EqualTo(2));

            Assert.That(
                tempos[0].MicrosecondsPerQuarterNote,
                Is.EqualTo(500000));

            Assert.That(
                tempos[1].MicrosecondsPerQuarterNote,
                Is.EqualTo(400000));
        }

        [Test]
        public void Convert_CreatesTimeSignature()
        {
            var midi = ConvertNotes();

            var signature = midi.GetTrackChunks()
                .First()
                .Events
                .OfType<TimeSignatureEvent>()
                .Single();

            Assert.That(signature.Numerator, Is.EqualTo(4));
            Assert.That(signature.Denominator, Is.EqualTo(4));
        }
    }
}
