using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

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
    }
}
