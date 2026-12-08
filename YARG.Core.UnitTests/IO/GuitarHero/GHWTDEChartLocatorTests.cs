using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHWTDEChartLocatorTests
    {
        private const string CHECKSUM = "test_song";
        private const uint FILE_KEY = 0x12345678;
        private const uint OTHER_NAME = 0x87654321;
        private const uint SCRIPT_TYPE = 0x00200700;

        private static void WriteUInt32(byte[] data, int offset, uint value)
        {
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(offset, 4), value);
        }

        private static byte[] CreateQb(params uint[] words)
        {
            var data = new byte[GHQbReader.HEADER_SIZE + words.Length * 4];
            WriteUInt32(data, 4, (uint)data.Length);
            for (int i = 0; i < words.Length; i++)
            {
                WriteUInt32(data, GHQbReader.HEADER_SIZE + i * 4, words[i]);
            }
            return data;
        }

        private static byte[] CreateChart(string omitted = "", string wrongType = "",
            string checksum = CHECKSUM)
        {
            var words = new List<uint>();
            foreach (string suffix in new[] { "fretbars", "timesig", "song_expert" })
            {
                if (suffix == omitted)
                    continue;

                uint dataOffset = (uint)(GHQbReader.HEADER_SIZE + words.Count * 4 + 20);
                words.AddRange(new uint[]
                {
                    GHQbReader.TYPE_SECTION_ARRAY,
                    GHQbKey.Compute($"{checksum}_{suffix}"), FILE_KEY, dataOffset, 0
                });

                if (suffix == wrongType)
                {
                    words.AddRange(new uint[] { GHQbReader.TYPE_ARRAY_EMPTY, 0, 0 });
                }
                else if (suffix == "timesig")
                {
                    words.AddRange(new uint[]
                    {
                        GHQbReader.TYPE_ARRAY_ARRAY, 1, dataOffset + 12,
                        GHQbReader.TYPE_ARRAY_INTEGER, 3, dataOffset + 24,
                        0, 4, 4
                    });
                }
                else
                {
                    words.AddRange(new uint[]
                    {
                        GHQbReader.TYPE_ARRAY_INTEGER, 2, dataOffset + 12,
                        0, suffix == "fretbars" ? 500u : 0x00010064u
                    });
                }
            }
            return CreateQb(words.ToArray());
        }

        private static byte[] CreateScriptCandidate() => CreateQb(SCRIPT_TYPE);

        private static byte[] CreatePak(params (uint Type, uint Name, byte[] Data)[] items)
        {
            const int headerSize = 32;
            int payloadOffset = (items.Length + 1) * headerSize;
            int size = payloadOffset;
            foreach (var item in items)
                size += item.Data.Length;

            var data = new byte[size];
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                int headerOffset = i * headerSize;
                WriteUInt32(data, headerOffset, item.Type);
                WriteUInt32(data, headerOffset + 4, (uint)(payloadOffset - headerOffset));
                WriteUInt32(data, headerOffset + 8, (uint)item.Data.Length);
                WriteUInt32(data, headerOffset + 16, (uint)(i + 1));
                WriteUInt32(data, headerOffset + 20, item.Name);
                Buffer.BlockCopy(item.Data, 0, data, payloadOffset, item.Data.Length);
                payloadOffset += item.Data.Length;
            }
            WriteUInt32(data, items.Length * headerSize, 0x2CB3EF3B);
            return data;
        }

        private static void WithPak(byte[] data, Action<string, List<GHPakEntry>> test)
        {
            string path = Path.Combine(Path.GetTempPath(), $"yarg-gh-{Guid.NewGuid():N}.pak.xen");
            try
            {
                File.WriteAllBytes(path, data);
                test(path, GHPakReader.ReadEntries(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FindChartWithMatchingOrDifferentName(bool matchingName)
        {
            uint name = matchingName ? GHQbKey.Compute(CHECKSUM) : OTHER_NAME;
            WithPak(CreatePak((GHPakReader.TYPE_QB, name, CreateChart())), (path, entries) =>
            {
                Assert.That(GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM),
                    Is.SameAs(entries[0]));
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SkipScriptWithDifferentOrMatchingName(bool sameName)
        {
            uint name = GHQbKey.Compute(CHECKSUM);
            WithPak(CreatePak(
                (GHPakReader.TYPE_QB, sameName ? name : OTHER_NAME, CreateScriptCandidate()),
                (GHPakReader.TYPE_QB, name, CreateChart())), (path, entries) =>
            {
                Assert.That(GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM),
                    Is.SameAs(entries[1]));
            });
        }

        [TestCase("fretbars")]
        [TestCase("timesig")]
        [TestCase("song_expert")]
        public void RejectMissingRequiredSection(string suffix)
        {
            WithPak(CreatePak((GHPakReader.TYPE_QB, OTHER_NAME, CreateChart(omitted: suffix))),
                (path, entries) =>
                {
                    var ex = Assert.Throws<InvalidDataException>(() =>
                        GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM));
                    Assert.That(ex!.Message, Does.Contain("No supported chart QB"));
                });
        }

        [TestCase("fretbars")]
        [TestCase("timesig")]
        [TestCase("song_expert")]
        public void RejectWrongRequiredArrayType(string suffix)
        {
            WithPak(CreatePak((GHPakReader.TYPE_QB, OTHER_NAME, CreateChart(wrongType: suffix))),
                (path, entries) =>
                {
                    var ex = Assert.Throws<InvalidDataException>(() =>
                        GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM));
                    Assert.That(ex!.Message, Does.Contain("unexpected chart array types"));
                });
        }

        [Test]
        public void RejectAmbiguousCharts()
        {
            WithPak(CreatePak(
                (GHPakReader.TYPE_QB, GHQbKey.Compute(CHECKSUM), CreateChart()),
                (GHPakReader.TYPE_QB, OTHER_NAME, CreateChart())), (path, entries) =>
                {
                    var ex = Assert.Throws<InvalidDataException>(() =>
                        GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM));
                    Assert.That(ex!.Message, Does.Contain("Multiple chart QBs"));
                });
        }

        [Test]
        public void RejectPakWithoutQbEntries()
        {
            WithPak(CreatePak((GHPakReader.TYPE_QS, OTHER_NAME, CreateChart())), (path, entries) =>
            {
                Assert.Throws<InvalidDataException>(() =>
                    GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM));
            });
        }

        [Test]
        public void SkipMalformedQbBeforeValidChart()
        {
            WithPak(CreatePak(
                (GHPakReader.TYPE_QB, OTHER_NAME, new byte[4]),
                (GHPakReader.TYPE_QB, OTHER_NAME, CreateChart())), (path, entries) =>
                {
                    Assert.That(GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM),
                        Is.SameAs(entries[1]));
                });
        }

        [Test]
        public void IgnoreChartForDifferentChecksumEvenWithMatchingName()
        {
            WithPak(CreatePak(
                (GHPakReader.TYPE_QB, GHQbKey.Compute(CHECKSUM), CreateChart(checksum: "another_song")),
                (GHPakReader.TYPE_QB, OTHER_NAME, CreateChart())), (path, entries) =>
                {
                    Assert.That(GHWTDEChartLocator.FindChartEntry(path, entries, CHECKSUM),
                        Is.SameAs(entries[1]));
                });
        }
    }
}
