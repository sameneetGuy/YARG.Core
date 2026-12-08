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
                Assert.Ignore(
                    "GHWTDE test song directory not configured.");
                return;
            }

            string iniPath = Path.Combine(
                directory, "song.ini");

            var metadata = GHWTDEIniReader.Read(iniPath);

            Assert.That(metadata, Is.Not.Null);

            uint songKey = GHQbKey.Compute(
                metadata!.Checksum);

            TestContext.Out.WriteLine(
                $"Title: {metadata.Title}");

            TestContext.Out.WriteLine(
                $"Artist: {metadata.Artist}");

            TestContext.Out.WriteLine(
                $"Checksum: 0x{songKey:X8}");

            string contentPath = Path.Combine(
                directory, "Content");

            string[] pakFiles = Directory.GetFiles(
                contentPath, "*_song.pak.xen");

            Assert.That(pakFiles.Length, Is.EqualTo(1));

            string pakPath = pakFiles[0];

            var entries = GHPakReader.ReadEntries(pakPath);

            Assert.That(entries, Is.Not.Empty);

            TestContext.Out.WriteLine(
                $"PAK entries: {entries.Count}");

            foreach (var group in entries.GroupBy(e => e.Type))
            {
                TestContext.Out.WriteLine(
                    $"Type 0x{group.Key:X8}: {group.Count()} entries");
            }

            var chartEntries = entries.Where(e =>
                e.Type == GHPakReader.TYPE_QB &&
                e.Name == songKey).ToArray();

            Assert.That(chartEntries.Length, Is.EqualTo(1));

            var chartEntry = chartEntries[0];

            byte[] chartData = GHPakReader.ReadEntry(
                pakPath, chartEntry);

            Assert.That(chartData.Length,
                Is.EqualTo(chartEntry.Size));

            Assert.That(chartData.Length,
                Is.GreaterThanOrEqualTo(28));

            TestContext.Out.WriteLine(
                $"Chart offset: {chartEntry.Offset}");

            TestContext.Out.WriteLine(
                $"Chart size: {chartData.Length}");

            TestContext.Out.WriteLine(
                $"Chart header: {BitConverter.ToString(
                    chartData.Take(64).ToArray())}");
			
			var qb = new GHQbReader(chartData);

			TestContext.Out.WriteLine(
				$"QB declared size: {qb.DeclaredSize}");

			string checksum = metadata.Checksum;

			string[] candidateSections =
			{
				$"{checksum}_fretbars",
				$"{checksum}_timesig",
				$"{checksum}_song_easy",
				$"{checksum}_song_medium",
				$"{checksum}_song_hard",
				$"{checksum}_song_expert",
				$"{checksum}_song_rhythm_expert",
				$"{checksum}_song_drum_expert",
				$"{checksum}_vocals",
				$"{checksum}_expert_star",
				$"{checksum}_expert_tapping",
				$"{checksum}_markers"
			};

			foreach (string section in candidateSections)
			{
				uint key = GHQbKey.Compute(section);

				for (int offset = GHQbReader.HEADER_SIZE;
					 offset <= qb.Length - 20;
					 offset += 4)
				{
					if (qb.ReadUInt32(offset) !=
						GHQbReader.TYPE_SECTION_ARRAY)
					{
						continue;
					}

					if (qb.ReadUInt32(offset + 4) != key)
					{
						continue;
					}

					uint pointer = qb.ReadUInt32(offset + 12);

					if (pointer > (uint)(qb.Length - 8))
					{
						continue;
					}

					uint arrayType = qb.ReadType((int)pointer);

					uint count = qb.ReadUInt32((int)pointer + 4);

					TestContext.Out.WriteLine(
						$"{section} | " +
						$"Key=0x{key:X8} | " +
						$"Section=0x{offset:X} | " +
						$"Data=0x{pointer:X} | " +
						$"Type=0x{arrayType:X8} | " +
						$"Count={count}");

					
					if (arrayType == GHQbReader.TYPE_ARRAY_INTEGER)
					{
						int[] values = qb.ReadIntegerArray((int)pointer);

						TestContext.Out.WriteLine(
							$"First values: {string.Join(", ", values.Take(12))}");

						if (section == $"{checksum}_fretbars")
						{
							var tempoMap = new GHTempoMap(values);

							TestContext.Out.WriteLine(
								$"Tempo map resolution: {tempoMap.Resolution}");

							TestContext.Out.WriteLine(
								$"Fretbar count: {tempoMap.FretbarCount}");

							TestContext.Out.WriteLine(
								$"Last fretbar: {values[values.Length - 1]}ms");

							for (int i = 0; i < Math.Min(12, values.Length - 1); i++)
							{
								long tick = tempoMap.MillisecondsToTicks(values[i]);

								double restoredTime =
									tempoMap.TicksToMilliseconds(tick);

								Assert.That(restoredTime,
									Is.EqualTo(values[i]).Within(0.001));

								TestContext.Out.WriteLine(
									$"Beat={i} | " +
									$"Time={values[i]}ms | " +
									$"Tick={tick} | " +
									$"BPM={tempoMap.GetBpm(i):F3} | " +
									$"Tempo={tempoMap.GetTempoMicroseconds(i)}");
							}
						}
						
						// Decode Expert guitar notes
						if (section == $"{checksum}_song_expert")
						{
							var notes = GHWTNoteReader.Read(values);

							Assert.That(notes, Is.Not.Empty);

							TestContext.Out.WriteLine(
								$"Expert note events: {notes.Length}");

							TestContext.Out.WriteLine(
								$"HOPO events: {notes.Count(n => n.IsHopo)}");

							TestContext.Out.WriteLine(
								$"Open note events: {notes.Count(n => n.Open)}");

							foreach (var note in notes.Take(12))
							{
								TestContext.Out.WriteLine(
									$"Time={note.Time}ms | " +
									$"Duration={note.Duration}ms | " +
									$"Frets={Convert.ToString(note.FretMask, 2).PadLeft(6, '0')} | " +
									$"HOPO={note.IsHopo} | " +
									$"Flags=0x{note.AdditionalFlags:X}");
							}
						}
					}
					else if (arrayType == GHQbReader.TYPE_ARRAY_ARRAY)
					{
						int[][] arrays = qb.ReadIntegerArrayArray(
							(int)pointer);

						TestContext.Out.WriteLine(
							$"Nested arrays: {arrays.Length}");

						for (int i = 0; i < arrays.Length; i++)
						{
							TestContext.Out.WriteLine(
								$"  [{i:D2}] " +
								string.Join(", ", arrays[i]));
						}
					}
				}
			}
			
            var qsEntry = entries.FirstOrDefault(e =>
                e.Type == GHPakReader.TYPE_QS &&
                e.Name == songKey);

            if (qsEntry != null)
			{
				byte[] qsData = GHPakReader.ReadEntry(
					pakPath, qsEntry);

				var strings = GHQsReader.Read(qsData);

				Assert.That(strings, Is.Not.Empty);

				TestContext.Out.WriteLine(
					$"QS size: {qsData.Length}");

				TestContext.Out.WriteLine(
					$"QS strings: {strings.Count}");

				foreach (var item in strings.Take(20))
				{
					TestContext.Out.WriteLine(
						$"0x{item.Key:X8}: {item.Value}");
				}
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

			var chartEntry = entries.Single(e =>
				e.Type == GHPakReader.TYPE_QB &&
				e.Name == songKey);

			byte[] chartData = GHPakReader.ReadEntry(
				pakPath, chartEntry);

			var qb = new GHQbReader(chartData);

			int fretbarOffset = FindArraySection(
				qb, $"{checksum}_fretbars");

			int noteOffset = FindArraySection(
				qb, $"{checksum}_song_expert");

			int timeSignatureOffset = FindArraySection(
				qb, $"{checksum}_timesig");

			int[] fretbars = qb.ReadIntegerArray(
				fretbarOffset);

			int[] noteValues = qb.ReadIntegerArray(
				noteOffset);

			int[][] timeSignatures = qb.ReadIntegerArrayArray(
				timeSignatureOffset);

			int starPowerOffset = FindArraySection(
				qb, $"{checksum}_expert_star");

			int tappingOffset = FindArraySection(
				qb, $"{checksum}_expert_tapping");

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
		
		private static int FindArraySection(
			GHQbReader qb, string sectionName)
		{
			uint key = GHQbKey.Compute(sectionName);

			int result = -1;

			for (int offset = GHQbReader.HEADER_SIZE;
				 offset <= qb.Length - 20;
				 offset += 4)
			{
				if (qb.ReadUInt32(offset) !=
					GHQbReader.TYPE_SECTION_ARRAY)
				{
					continue;
				}

				if (qb.ReadUInt32(offset + 4) != key)
				{
					continue;
				}

				uint pointer = qb.ReadUInt32(offset + 12);

				if (pointer > (uint)(qb.Length - 8))
				{
					continue;
				}

				uint type = qb.ReadType((int)pointer);

				if (type != GHQbReader.TYPE_ARRAY_INTEGER &&
					type != GHQbReader.TYPE_ARRAY_ARRAY)
				{
					continue;
				}

				if (result != -1)
				{
					throw new InvalidDataException(
						$"Duplicate QB section: {sectionName}");
				}

				result = (int)pointer;
			}

			if (result == -1)
			{
				throw new InvalidDataException(
					$"QB section not found: {sectionName}");
			}

			return result;
		}
    }
}
