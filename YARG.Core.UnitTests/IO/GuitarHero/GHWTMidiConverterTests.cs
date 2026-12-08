using System.Linq;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;
using YARG.Core.Chart;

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

            var result = midi.GetNotes().Where(n =>
				(int)n.NoteNumber >= 95 &&
				(int)n.NoteNumber <= 100).Single();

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

            var result = midi.GetNotes().Where(n =>
				(int)n.NoteNumber >= 95 &&
				(int)n.NoteNumber <= 100).Single();

            Assert.That(result.Time, Is.EqualTo(480));
            Assert.That(result.Length, Is.EqualTo(240));
        }

        [Test]
        public void Convert_ExpandsChord()
        {
            var note = new GHWTNote(
                500, 0x000500FAu);

            var midi = ConvertNotes(note);

            var notes = midi.GetNotes().Where(n =>
				(int)n.NoteNumber >= 95 &&
				(int)n.NoteNumber <= 100).ToArray();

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

            var notes = midi.GetNotes().Where(n =>
				(int)n.NoteNumber >= 95 &&
				(int)n.NoteNumber <= 100)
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
	
		[Test]
		public void Convert_PreservesOpenNoteInSongChart()
		{
			var midi = ConvertNotes(
				new GHWTNote(500, 0x002000FAu));

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var notes = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert)
				.Notes;

			Assert.That(notes.Count, Is.EqualTo(1));

			Assert.That(
				notes[0].Fret,
				Is.EqualTo((int)FiveFretGuitarFret.Open));

			Assert.That(notes[0].NoteMask, Is.EqualTo(0x40));
		}

		[Test]
		public void Convert_PreservesForcedHopo()
		{
			var midi = ConvertNotes(
				new GHWTNote(0, 0x00010064u),
				new GHWTNote(500, 0x00420064u));

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var notes = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert)
				.Notes;

			Assert.That(notes.Count, Is.EqualTo(2));

			Assert.That(
				notes[1].Type,
				Is.EqualTo(GuitarNoteType.Hopo));
		}

		[Test]
		public void Convert_PreservesForcedStrum()
		{
			var midi = ConvertNotes(
				new GHWTNote(0, 0x00010064u),
				new GHWTNote(50, 0x00020064u));

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var notes = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert)
				.Notes;

			Assert.That(notes.Count, Is.EqualTo(2));

			Assert.That(
				notes[1].Type,
				Is.EqualTo(GuitarNoteType.Strum));
		}

		[Test]
		public void Convert_PreservesChordMaskInSongChart()
		{
			var midi = ConvertNotes(
				new GHWTNote(500, 0x000500FAu));

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var difficulty = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert);

			Assert.That(
				difficulty.Notes.Count,
				Is.EqualTo(1));

			Assert.That(
				difficulty.GetTotalNoteCount(),
				Is.EqualTo(2));

			Assert.That(
				difficulty.Notes[0].NoteMask,
				Is.EqualTo(0x05));
		}

		[Test]
		public void Convert_DetectsExtendedSustainInSongChart()
		{
			var midi = ConvertNotes(
				new GHWTNote(0, 0x000103E8u),
				new GHWTNote(500, 0x000200FAu));

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var notes = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert)
				.Notes;

			Assert.That(notes.Count, Is.EqualTo(2));

			Assert.That(
				notes[0].IsExtendedSustain,
				Is.True);

			Assert.That(
				notes[0].TimeLength,
				Is.EqualTo(1.0).Within(0.002));
		}

		[Test]
		public void Convert_PreservesStarPowerPhrase()
		{
			var midi = GHWTMidiConverter.Convert(
				CreateTempoMap(),
				new[]
				{
					new GHWTNote(0, 0x00010064u),
					new GHWTNote(500, 0x00020064u),
					new GHWTNote(1000, 0x00040064u),
					new GHWTNote(1500, 0x00080064u)
				},
				new[]
				{
					new[] { 0, 4, 4 }
				},
				starPowerPhrases: new[]
				{
					new[] { 500, 1000, 2 }
				});

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var difficulty = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert);

			var notes = difficulty.Notes;

			Assert.That(notes.Count, Is.EqualTo(4));
			Assert.That(difficulty.Phrases.Count, Is.EqualTo(1));

			Assert.That(notes[0].IsStarPower, Is.False);

			Assert.That(notes[1].IsStarPower, Is.True);
			Assert.That(notes[1].IsStarPowerStart, Is.True);

			Assert.That(notes[2].IsStarPower, Is.True);
			Assert.That(notes[2].IsStarPowerEnd, Is.True);

			Assert.That(notes[3].IsStarPower, Is.False);
		}

		[Test]
		public void Convert_PreservesTappingPhrase()
		{
			var midi = GHWTMidiConverter.Convert(
				CreateTempoMap(),
				new[]
				{
					new GHWTNote(0, 0x00010064u),
					new GHWTNote(500, 0x00020064u),
					new GHWTNote(1000, 0x00440064u),
					new GHWTNote(1500, 0x00080064u)
				},
				new[]
				{
					new[] { 0, 4, 4 }
				},
				tappingPhrases: new[]
				{
					new[] { 500, 1000, 1 }
				});

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var notes = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert)
				.Notes;

			Assert.That(notes.Count, Is.EqualTo(4));

			Assert.That(notes[0].IsStrum, Is.True);
			Assert.That(notes[1].IsTap, Is.True);
			Assert.That(notes[2].IsTap, Is.True);
			Assert.That(notes[3].IsStrum, Is.True);
		}

		[Test]
		public void Convert_PreservesOverlappingTapAndStarPower()
		{
			var midi = GHWTMidiConverter.Convert(
				CreateTempoMap(),
				new[]
				{
					new GHWTNote(500, 0x00010064u),
					new GHWTNote(1000, 0x00020064u)
				},
				new[]
				{
					new[] { 0, 4, 4 }
				},
				starPowerPhrases: new[]
				{
					new[] { 500, 1000, 2 }
				},
				tappingPhrases: new[]
				{
					new[] { 500, 1000, 1 }
				});

			var settings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in settings, midi);

			var notes = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert)
				.Notes;

			Assert.That(notes.Count, Is.EqualTo(2));

			Assert.That(
				notes.All(n => n.IsTap && n.IsStarPower),
				Is.True);
		}

		[Test]
		public void Convert_RejectsInvalidPhrase()
		{
			Assert.Throws<System.IO.InvalidDataException>(() =>
				GHWTMidiConverter.Convert(
					CreateTempoMap(),
					new GHWTNote[0],
					new int[0][],
					starPowerPhrases: new[]
					{
						new[] { 500, -100 }
					}));
		}

		[Test]
		public void Convert_PreservesOverlappingSameFretNotes()
		{
			var tempoMap = new GHTempoMap(
				new[] { 0, 500, 1000, 1500, 2000 });

			var notes = new[]
			{
				new GHWTNote(500, 0x0004003Fu),
				new GHWTNote(550, 0x0004003Fu)
			};

			var midi = GHWTMidiConverter.Convert(
				tempoMap,
				notes,
				new[] { new[] { 0, 4, 4 } });

			var parseSettings = ParseSettings.Default_Midi;

			var chart = SongChart.FromMidi(
				in parseSettings, midi);

			var difficulty = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert);

			Assert.That(difficulty.Notes.Count, Is.EqualTo(2));

			Assert.That(
				difficulty.GetTotalNoteCount(),
				Is.EqualTo(2));

			Assert.That(
				difficulty.Notes[0].Tick,
				Is.EqualTo(480));

			Assert.That(
				difficulty.Notes[1].Tick,
				Is.EqualTo(528));
		}

		[Test]
		public void Convert_TruncatesOnlyOverlappingSameFret()
		{
			var tempoMap = new GHTempoMap(
				new[] { 0, 500, 1000, 1500, 2000 });

			var notes = new[]
			{
				new GHWTNote(500, 0x000401F4u),
				new GHWTNote(750, 0x0004003Fu)
			};

			var midi = GHWTMidiConverter.Convert(
				tempoMap,
				notes,
				new[] { new[] { 0, 4, 4 } });

			var yellowNotes = midi.GetNotes()
				.Where(n => (int)n.NoteNumber == 98)
				.OrderBy(n => n.Time)
				.ToArray();

			Assert.That(yellowNotes.Length, Is.EqualTo(2));

			Assert.That(
				yellowNotes[0].Time,
				Is.EqualTo(480));

			Assert.That(
				yellowNotes[0].Length,
				Is.EqualTo(240));

			Assert.That(
				yellowNotes[0].Time + yellowNotes[0].Length,
				Is.EqualTo(yellowNotes[1].Time));
		}

		[Test]
		public void Convert_PreservesDifferentFretOverlaps()
		{
			var tempoMap = new GHTempoMap(
				new[] { 0, 500, 1000, 1500, 2000 });

			var notes = new[]
			{
				new GHWTNote(500, 0x000101F4u),
				new GHWTNote(750, 0x0002003Fu)
			};

			var midi = GHWTMidiConverter.Convert(
				tempoMap,
				notes,
				new[] { new[] { 0, 4, 4 } });

			var green = midi.GetNotes()
				.Single(n => (int)n.NoteNumber == 96);

			var red = midi.GetNotes()
				.Single(n => (int)n.NoteNumber == 97);

			Assert.That(green.Length, Is.EqualTo(480));

			Assert.That(
				green.Time + green.Length,
				Is.GreaterThan(red.Time));
		}

		[Test]
		public void Convert_TruncatesOnlyRepeatedFretInChord()
		{
			var tempoMap = new GHTempoMap(
				new[] { 0, 500, 1000, 1500, 2000 });

			var notes = new[]
			{
				// Green + Red, duration 500 ms.
				new GHWTNote(500, 0x000301F4u),

				// Red, duration 63 ms.
				new GHWTNote(750, 0x0002003Fu)
			};

			var midi = GHWTMidiConverter.Convert(
				tempoMap,
				notes,
				new[] { new[] { 0, 4, 4 } });

			var green = midi.GetNotes()
				.Single(n => (int)n.NoteNumber == 96);

			var reds = midi.GetNotes()
				.Where(n => (int)n.NoteNumber == 97)
				.OrderBy(n => n.Time)
				.ToArray();

			Assert.That(reds.Length, Is.EqualTo(2));

			Assert.That(green.Length, Is.EqualTo(480));

			Assert.That(reds[0].Length, Is.EqualTo(240));

			Assert.That(
				reds[0].Time + reds[0].Length,
				Is.EqualTo(reds[1].Time));
		}
	}
}
