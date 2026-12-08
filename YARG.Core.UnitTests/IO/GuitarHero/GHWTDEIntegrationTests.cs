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
