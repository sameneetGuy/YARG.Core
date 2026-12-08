using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;
using Melanchall.DryWetMidi.Interaction;
using YARG.Core.Chart;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTDEIntegrationTests
    {
        [Test]
        public void ReadRealWTDEPackage()
        {
            string? directory = Environment.GetEnvironmentVariable(
                "YARG_TEST_GHWTDE_SONG");

            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore("GHWTDE test song directory not configured.");
                return;
            }

            var metadata = GHWTDEIniReader.Read(
                Path.Combine(directory, "song.ini"));

            Assert.That(metadata, Is.Not.Null);

            string checksum = metadata!.Checksum;
            uint songKey = GHQbKey.Compute(checksum);

            string[] pakFiles = Directory.GetFiles(
                Path.Combine(directory, "Content"), "*_song.pak.xen");

            Assert.That(pakFiles.Length, Is.EqualTo(1));

            string pakPath = pakFiles[0];
            var entries = GHPakReader.ReadEntries(pakPath);

            Assert.That(entries, Is.Not.Empty);

            var chartEntry = GHWTDEChartLocator.FindChartEntry(
				pakPath,
				entries,
				metadata.Checksum);

			byte[] chartData = GHPakReader.ReadEntry(pakPath, chartEntry);

            Assert.That(chartData.Length, Is.EqualTo(chartEntry.Size));
            Assert.That(chartData.Length, Is.GreaterThanOrEqualTo(GHQbReader.HEADER_SIZE));

            var qb = new GHQbReader(chartData);
            var sectionIndex = qb.BuildSectionIndex();

            Assert.That(sectionIndex.Count, Is.GreaterThan(0));

            // Preserve the file-key consistency check from the structural diagnostic.
            uint expectedFileKey = qb.ReadUInt32(GHQbReader.HEADER_SIZE + 8);

            foreach (int dataOffset in sectionIndex.Values)
            {
                Assert.That(qb.ReadUInt32(dataOffset - 12),
                    Is.EqualTo(expectedFileKey));
            }

            int[] fretbars = qb.ReadIntegerArray(
                sectionIndex[GHQbKey.Compute($"{checksum}_fretbars")]);

            var tempoMap = new GHTempoMap(fretbars);

            for (int i = 0; i < Math.Min(12, fretbars.Length - 1); i++)
            {
                long tick = tempoMap.MillisecondsToTicks(fretbars[i]);
                double restoredTime = tempoMap.TicksToMilliseconds(tick);

                Assert.That(restoredTime,
                    Is.EqualTo(fretbars[i]).Within(0.001));
            }

            int[] noteValues = qb.ReadIntegerArray(
                sectionIndex[GHQbKey.Compute($"{checksum}_song_expert")]);

            var notes = GHWTNoteReader.Read(noteValues);
            Assert.That(notes, Is.Not.Empty);

            TestContext.Out.WriteLine($"Song: {metadata.Title} - {metadata.Artist}");
            TestContext.Out.WriteLine($"PAK entries: {entries.Count}");
            TestContext.Out.WriteLine($"QB size: {qb.DeclaredSize}");
            TestContext.Out.WriteLine($"Indexed QB sections: {sectionIndex.Count}");
            TestContext.Out.WriteLine($"Fretbars: {fretbars.Length}");
            TestContext.Out.WriteLine($"Expert note events: {notes.Length}");

            var qsEntry = entries.FirstOrDefault(e =>
                e.Type == GHPakReader.TYPE_QS &&
                e.Name == songKey);

            if (qsEntry != null)
            {
                byte[] qsData = GHPakReader.ReadEntry(pakPath, qsEntry);
                var strings = GHQsReader.Read(qsData);

                Assert.That(strings, Is.Not.Empty);

                TestContext.Out.WriteLine($"QS strings: {strings.Count}");
            }
        }

        [Test]
        public void ConvertRealWTDEPackageToSongChart()
        {
            string? directory = Environment.GetEnvironmentVariable(
                "YARG_TEST_GHWTDE_SONG");

            if (string.IsNullOrWhiteSpace(directory))
            {
                Assert.Ignore(
                    "GHWTDE test song directory not configured.");
                return;
            }

            var metadata = GHWTDEIniReader.Read(
                Path.Combine(directory, "song.ini"));

            Assert.That(metadata, Is.Not.Null);

            string checksum = metadata!.Checksum;

            string pakPath = Directory.GetFiles(
                Path.Combine(directory, "Content"),
                "*_song.pak.xen").Single();

            var entries = GHPakReader.ReadEntries(pakPath);

            uint songKey = GHQbKey.Compute(checksum);

            var chartEntry = GHWTDEChartLocator.FindChartEntry(
				pakPath,
				entries,
				metadata.Checksum);

            byte[] chartData = GHPakReader.ReadEntry(
                pakPath, chartEntry);

            var qb = new GHQbReader(chartData);
            var sectionIndex = qb.BuildSectionIndex();

            TestContext.Out.WriteLine(
                $"Indexed QB sections: {sectionIndex.Count}");

            Assert.That(sectionIndex.Count, Is.Not.Zero);

            int fretbarOffset = sectionIndex[
                GHQbKey.Compute($"{checksum}_fretbars")];

            int noteOffset = sectionIndex[
                GHQbKey.Compute($"{checksum}_song_expert")];

            int timeSignatureOffset = sectionIndex[
                GHQbKey.Compute($"{checksum}_timesig")];

            int[] fretbars = qb.ReadIntegerArray(
                fretbarOffset);

            int[] noteValues = qb.ReadIntegerArray(
                noteOffset);

            int[][] timeSignatures = qb.ReadIntegerArrayArray(
                timeSignatureOffset);

            int starPowerOffset = sectionIndex[
                GHQbKey.Compute($"{checksum}_expert_star")];

            int tappingOffset = sectionIndex[
                GHQbKey.Compute($"{checksum}_expert_tapping")];

            int[][] starPowerPhrases = qb.ReadIntegerArrayArray(
                starPowerOffset);

            int[][] tappingPhrases = qb.ReadIntegerArrayArray(
                tappingOffset);

            var tempoMap = new GHTempoMap(fretbars);

            var notes = GHWTNoteReader.Read(noteValues);

            Assert.That(notes, Is.Not.Empty);

            var midi = GHWTMidiConverter.Convert(
                tempoMap,
                notes,
                timeSignatures,
                starPowerPhrases,
                tappingPhrases);

            var midiNotes = midi.GetNotes()
                .Where(n =>
                    (int)n.NoteNumber >= 95 &&
                    (int)n.NoteNumber <= 100)
                .ToArray();

            Assert.That(midiNotes, Is.Not.Empty);

            int expectedMidiNotes = 0;

            foreach (var note in notes)
            {
                for (int fret = 0; fret < 6; fret++)
                {
                    if ((note.FretMask & (1 << fret)) != 0)
                    {
                        expectedMidiNotes++;
                    }
                }
            }

            TestContext.Out.WriteLine(
                $"Song: {metadata.Title}");

            TestContext.Out.WriteLine(
                $"GH note events: {notes.Length}");

            TestContext.Out.WriteLine(
                $"Expected MIDI notes: {expectedMidiNotes}");

            TestContext.Out.WriteLine(
                $"Actual MIDI notes: {midiNotes.Length}");

            Assert.That(midiNotes.Length,
                Is.EqualTo(expectedMidiNotes));

            var parseSettings = ParseSettings.Default_Midi;

            var songChart = SongChart.FromMidi(
                in parseSettings, midi);

            Assert.That(songChart, Is.Not.Null);

            var difficulty = songChart.FiveFretGuitar
                .GetDifficulty(YARG.Core.Difficulty.Expert);

            var chartNotes = difficulty.Notes;

            Assert.That(chartNotes, Is.Not.Empty);

            int individualNoteCount = 0;

            foreach (var note in chartNotes)
            {
                foreach (var individualNote in note.AllNotes)
                {
                    individualNoteCount++;
                }
            }

            TestContext.Out.WriteLine(
                "SongChart successfully created from GHWTDE package.");

            TestContext.Out.WriteLine(
                $"SongChart note events: {chartNotes.Count}");

            TestContext.Out.WriteLine(
                $"SongChart individual notes: {individualNoteCount}");

            TestContext.Out.WriteLine(
                $"Expected GH events: {notes.Length}");

            TestContext.Out.WriteLine(
                $"Expected individual notes: {expectedMidiNotes}");

            TestContext.Out.WriteLine(
                $"First note time: {chartNotes[0].Time:F6}s");

            TestContext.Out.WriteLine(
                $"First note tick: {chartNotes[0].Tick}");

            Assert.That(
                chartNotes.Count,
                Is.EqualTo(notes.Length),
                "SongChart event count differs from GH chart.");

            Assert.That(
                individualNoteCount,
                Is.EqualTo(expectedMidiNotes),
                "SongChart individual note count differs from MIDI.");

            Assert.That(
                chartNotes[0].Time,
                Is.EqualTo(notes[0].Time / 1000.0).Within(0.002));

            Assert.That(
                chartNotes[0].Tick,
                Is.EqualTo(tempoMap.MillisecondsToTicks(notes[0].Time)));


            int fretMaskMismatches = 0;
            int noteTypeMismatches = 0;

            for (int i = 0; i < notes.Length; i++)
            {
                var ghNote = notes[i];
                var yargNote = chartNotes[i];

                // GH uses bit 5 for open notes.
                // YARG uses bit 6 for open notes.
                int expectedMask = ghNote.FretMask & 0x1F;

                if (ghNote.Open)
                {
                    expectedMask |= 0x40;
                }

                if (yargNote.NoteMask != expectedMask)
                {
                    fretMaskMismatches++;
                }

                bool isTap = tappingPhrases.Any(phrase =>
                    ghNote.Time >= phrase[0] &&
                    ghNote.Time < (long)phrase[0] + phrase[1]);

                var expectedType = isTap
                    ? GuitarNoteType.Tap
                    : ghNote.IsHopo
                        ? GuitarNoteType.Hopo
                        : GuitarNoteType.Strum;

                if (yargNote.Type != expectedType)
                {
                    noteTypeMismatches++;

                    if (noteTypeMismatches <= 10)
                    {
                        TestContext.Out.WriteLine(
                            $"Type mismatch at {ghNote.Time}ms | " +
                            $"Expected={expectedType} | " +
                            $"Actual={yargNote.Type}");
                    }
                }
            }

            TestContext.Out.WriteLine(
                $"GH HOPO events: {notes.Count(n => n.IsHopo)}");

            TestContext.Out.WriteLine(
                $"YARG HOPO events: {chartNotes.Count(n => n.IsHopo)}");

            TestContext.Out.WriteLine(
                $"YARG strum events: {chartNotes.Count(n => n.IsStrum)}");

            TestContext.Out.WriteLine(
                $"YARG extended sustains: " +
                $"{chartNotes.Count(n => n.IsExtendedSustain)}");

            TestContext.Out.WriteLine(
                $"Fret mask mismatches: {fretMaskMismatches}");

            TestContext.Out.WriteLine(
                $"Note type mismatches: {noteTypeMismatches}");

            Assert.That(
                fretMaskMismatches,
                Is.Zero,
                "GH and YARG fret masks differ.");

            Assert.That(
                noteTypeMismatches,
                Is.Zero,
                "GH and YARG note types differ.");

            int expectedTapCount = 0;
            int expectedStarPowerNoteCount = 0;
            int starPowerMismatches = 0;

            for (int i = 0; i < notes.Length; i++)
            {
                var ghNote = notes[i];
                var yargNote = chartNotes[i];

                bool expectedTap = tappingPhrases.Any(phrase =>
                    ghNote.Time >= phrase[0] &&
                    ghNote.Time < (long)phrase[0] + phrase[1]);

                bool expectedStarPower = starPowerPhrases.Any(phrase =>
                    ghNote.Time >= phrase[0] &&
                    ghNote.Time < (long)phrase[0] + phrase[1]);

                if (expectedTap)
                {
                    expectedTapCount++;
                }

                if (expectedStarPower)
                {
                    expectedStarPowerNoteCount++;
                }

                if (yargNote.IsStarPower != expectedStarPower)
                {
                    starPowerMismatches++;

                    if (starPowerMismatches <= 10)
                    {
                        TestContext.Out.WriteLine(
                            $"Star Power mismatch at {ghNote.Time}ms");
                    }
                }
            }

            int actualTapCount = chartNotes.Count(n => n.IsTap);

            int actualStarPowerNoteCount =
                chartNotes.Count(n => n.IsStarPower);

            int actualStarPowerPhraseCount =
                chartNotes.Count(n => n.IsStarPowerStart);

            int actualStarPowerEndCount =
                chartNotes.Count(n => n.IsStarPowerEnd);

            TestContext.Out.WriteLine(
                $"GH tapping phrases: {tappingPhrases.Length}");

            TestContext.Out.WriteLine(
                $"Expected tap events: {expectedTapCount}");

            TestContext.Out.WriteLine(
                $"YARG tap events: {actualTapCount}");

            TestContext.Out.WriteLine(
                $"GH Star Power phrases: {starPowerPhrases.Length}");

            TestContext.Out.WriteLine(
                $"YARG Star Power starts: {actualStarPowerPhraseCount}");

            TestContext.Out.WriteLine(
                $"YARG Star Power ends: {actualStarPowerEndCount}");

            TestContext.Out.WriteLine(
                $"Expected Star Power events: {expectedStarPowerNoteCount}");

            TestContext.Out.WriteLine(
                $"YARG Star Power events: {actualStarPowerNoteCount}");

            TestContext.Out.WriteLine(
                $"Star Power mismatches: {starPowerMismatches}");

            Assert.That(
                actualTapCount,
                Is.EqualTo(expectedTapCount));

            Assert.That(
                actualStarPowerPhraseCount,
                Is.EqualTo(starPowerPhrases.Length));

            Assert.That(
                actualStarPowerEndCount,
                Is.EqualTo(starPowerPhrases.Length));

            Assert.That(
                actualStarPowerNoteCount,
                Is.EqualTo(expectedStarPowerNoteCount));

            Assert.That(
                starPowerMismatches,
                Is.Zero);

            double maximumTimingError = 0;
            double totalTimingError = 0;

            for (int i = 0; i < notes.Length; i++)
            {
                double expectedTime = notes[i].Time / 1000.0;
                double actualTime = chartNotes[i].Time;

                double error = Math.Abs(
                    expectedTime - actualTime);

                maximumTimingError = Math.Max(
                    maximumTimingError, error);

                totalTimingError += error;
            }

            double averageTimingError =
                totalTimingError / notes.Length;

            TestContext.Out.WriteLine(
                $"Maximum timing error: {maximumTimingError * 1000:F6}ms");

            TestContext.Out.WriteLine(
                $"Average timing error: {averageTimingError * 1000:F6}ms");

            Assert.That(
                maximumTimingError,
                Is.LessThanOrEqualTo(0.002),
                "SongChart timing error exceeds 2ms.");

            foreach (var note in chartNotes.Take(12))
            {
                int count = 0;

                foreach (var individualNote in note.AllNotes)
                {
                    count++;
                }

                TestContext.Out.WriteLine(
                    $"Tick={note.Tick} | " +
                    $"Time={note.Time:F6}s | " +
                    $"Length={note.TimeLength:F6}s | " +
                    $"Individual notes={count}");
            }
        }

		[Test]
		public void LoadRealWTDEPackageThroughChartLoader()
		{
			string? directory = Environment.GetEnvironmentVariable(
				"YARG_TEST_GHWTDE_SONG");

			if (string.IsNullOrWhiteSpace(directory))
			{
				Assert.Ignore(
					"GHWTDE test song directory not configured.");
				return;
			}

			var data = GHWTDEChartLoader.ReadChartData(directory);

			var chart = GHWTDEChartLoader.Load(directory);

			Assert.That(chart, Is.Not.Null);

			var difficulty = chart.FiveFretGuitar
				.GetDifficulty(YARG.Core.Difficulty.Expert);

			Assert.That(data.Fretbars.Length,
				Is.GreaterThanOrEqualTo(2));

			Assert.That(data.TimeSignatures, Is.Not.Empty);

			Assert.That(data.GuitarExpertNotes, Is.Not.Empty);

			Assert.That(
				difficulty.Notes.Count,
				Is.EqualTo(data.GuitarExpertNotes.Length));

			int expectedIndividualNotes = 0;

			foreach (var note in data.GuitarExpertNotes)
			{
				for (int fret = 0; fret < 6; fret++)
				{
					if ((note.FretMask & (1 << fret)) != 0)
					{
						expectedIndividualNotes++;
					}
				}
			}

			int actualIndividualNotes =
				difficulty.GetTotalNoteCount();

			Assert.That(
				actualIndividualNotes,
				Is.EqualTo(expectedIndividualNotes));

			double maximumTimingError = 0;

			for (int i = 0; i < difficulty.Notes.Count; i++)
			{
				double expectedTime =
					data.GuitarExpertNotes[i].Time / 1000.0;

				double actualTime =
					difficulty.Notes[i].Time;

				maximumTimingError = Math.Max(
					maximumTimingError,
					Math.Abs(expectedTime - actualTime));
			}

			Assert.That(
				maximumTimingError,
				Is.LessThanOrEqualTo(0.002));

			TestContext.Out.WriteLine(
				"GHWTDEChartLoader successfully loaded song.");

			TestContext.Out.WriteLine(
				$"Fretbars: {data.Fretbars.Length}");

			TestContext.Out.WriteLine(
				$"Expert events: {difficulty.Notes.Count}");

			TestContext.Out.WriteLine(
				$"Individual notes: {actualIndividualNotes}");

			TestContext.Out.WriteLine(
				$"Maximum timing error: " +
				$"{maximumTimingError * 1000:F6}ms");
		}

		[Test]
		[Explicit]
		public void DiagnoseWTDEPakEntries()
		{
			string? directory = Environment.GetEnvironmentVariable(
				"YARG_TEST_GHWTDE_SONG");

			if (string.IsNullOrWhiteSpace(directory))
			{
				Assert.Ignore("WTDE song directory not configured.");
				return;
			}

			var metadata = GHWTDEIniReader.Read(
				Path.Combine(directory, "song.ini"));

			Assert.That(metadata, Is.Not.Null);

			string checksum = metadata!.Checksum;

			uint songKey = GHQbKey.Compute(checksum);

			string pakPath = Directory.GetFiles(
				Path.Combine(directory, "Content"),
				"*_song.pak.xen").Single();

			var entries = GHPakReader.ReadEntries(pakPath);

			TestContext.Out.WriteLine(
				$"Song: {metadata.Title}");

			TestContext.Out.WriteLine(
				$"Artist: {metadata.Artist}");

			TestContext.Out.WriteLine(
				$"Checksum: {checksum}");

			TestContext.Out.WriteLine(
				$"Song key: 0x{songKey:X8}");

			TestContext.Out.WriteLine(
				$"PAK: {pakPath}");

			TestContext.Out.WriteLine(
				$"Total entries: {entries.Count}");

			foreach (var entry in entries)
			{
				TestContext.Out.WriteLine(
					$"Type=0x{entry.Type:X8} | " +
					$"Name=0x{entry.Name:X8} | " +
					$"FullName=0x{entry.FullName:X8} | " +
					$"Context=0x{entry.AssetContext:X8} | " +
					$"Parent=0x{entry.Parent:X8} | " +
					$"Offset=0x{entry.Offset:X8} | " +
					$"Size={entry.Size} | " +
					$"Flags=0x{entry.Flags:X8}");
			}

			TestContext.Out.WriteLine(
				"=== QB CANDIDATES ===");

			foreach (var entry in entries.Where(
				e => e.Type == GHPakReader.TYPE_QB))
			{
				TestContext.Out.WriteLine(
					$"QB Name=0x{entry.Name:X8} | " +
					$"FullName=0x{entry.FullName:X8} | " +
					$"Size={entry.Size}");

				try
				{
					byte[] data = GHPakReader.ReadEntry(
						pakPath, entry);

					var qb = new GHQbReader(data);

					var sections = qb.BuildSectionIndex();

					string[] expectedSections =
					{
						$"{checksum}_fretbars",
						$"{checksum}_timesig",
						$"{checksum}_song_expert",
						$"{checksum}_expert_star",
						$"{checksum}_expert_tapping"
					};

					foreach (string name in expectedSections)
					{
						uint key = GHQbKey.Compute(name);

						bool exists = sections.ContainsKey(key);

						TestContext.Out.WriteLine(
							$"  {name} | " +
							$"Key=0x{key:X8} | " +
							$"Exists={exists}");
					}
				}
				catch (Exception ex)
				{
					TestContext.Out.WriteLine(
						$"  QB inspection failed: " +
						$"{ex.GetType().Name}: {ex.Message}");
				}
			}
		}

    }
}
