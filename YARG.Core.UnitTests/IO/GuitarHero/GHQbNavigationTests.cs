
using System;
using System.Buffers.Binary;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHQbNavigationTests
    {
        private static byte[] CreateQb(params uint[] words)
        {
            var data = new byte[
                GHQbReader.HEADER_SIZE + words.Length * 4];

            BinaryPrimitives.WriteUInt32BigEndian(
                data.AsSpan(4, 4),
                (uint)data.Length);

            for (int i = 0; i < words.Length; i++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(
                    data.AsSpan(
                        GHQbReader.HEADER_SIZE + i * 4, 4),
                    words[i]);
            }

            return data;
        }

        [Test]
        public void ReadEmptyArray()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010000, 0, 0));

            Assert.That(
                qb.ReadIntegerArray(28),
                Is.Empty);

            Assert.That(
                qb.ReadIntegerArrayArray(28),
                Is.Empty);

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(40));
        }

        [Test]
        public void RejectInvalidEmptyArray()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010000, 0, 1));

            Assert.Throws<InvalidDataException>(
                () => qb.GetArrayEndOffset(28));
        }

        [Test]
        public void NavigateSingleIntegerArray()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010100, 1, 123));

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(40));
        }

        [Test]
        public void NavigateMultipleIntegerArray()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010100, 3, 40,
                100, 200, 300));

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(52));
        }

        [Test]
        public void NavigateNestedArray()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010C00, 2, 40,
                48, 60,
                0x00010100, 1, 100,
                0x00010100, 1, 200));

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(72));
        }

        [TestCase(0x00010100u)]
        [TestCase(0x00010200u)]
        [TestCase(0x00010D00u)]
        [TestCase(0x00011A00u)]
        [TestCase(0x00011C00u)]
        public void NavigateStructWithInlineValue(
            uint itemType)
        {
            var qb = new GHQbReader(CreateQb(
                0x00010A00, 1, 40,
                0x00000100, 48,
                itemType, 0x12345678, 42, 0));

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(64));
        }

        [Test]
        public void NavigateStructWithString()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010A00, 1, 40,
                0x00000100, 48,
                0x00010300, 0x12345678, 64, 0,
                0x54657374,
                0x00000000));

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(72));
        }

        [Test]
        public void NavigateStructWithNestedStruct()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010A00, 1, 40,
                0x00000100, 48,
                0x00010A00, 0x12345678, 64, 0,
                0x00000100, 72,
                0x00010200, 0x87654321, 0x3F800000, 0));

            Assert.That(
                qb.GetArrayEndOffset(28),
                Is.EqualTo(88));
        }

        [Test]
        public void RejectBackwardStructPointer()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010A00, 1, 40,
                0x00000100, 48,
                0x00010100, 0x12345678, 42, 48));

            Assert.Throws<InvalidDataException>(
                () => qb.GetArrayEndOffset(28));
        }

        [Test]
        public void RejectUnterminatedString()
        {
            var qb = new GHQbReader(CreateQb(
                0x00010A00, 1, 40,
                0x00000100, 48,
                0x00010300, 0x12345678, 64, 0,
                0x54657374));

            Assert.Throws<InvalidDataException>(
                () => qb.GetArrayEndOffset(28));
        }

		[Test]
		public void RejectDuplicateNonEmptySectionKey()
		{
			var qb = new GHQbReader(CreateQb(
				0x00200C00, 0x11111111,
				0x12345678, 48, 0,
				0x00010100, 1, 100,

				0x00200C00, 0x11111111,
				0x12345678, 80, 0,
				0x00010100, 1, 200));

			Assert.Throws<InvalidDataException>(
				() => qb.BuildSectionIndex());
		}

        [Test]
        public void BuildIndexWithTwoSections()
        {
            var qb = new GHQbReader(CreateQb(
                0x00200C00, 0x11111111,
                0x12345678, 48, 0,
                0x00010100, 1, 100,

                0x00200C00, 0x22222222,
                0x12345678, 80, 0,
                0x00010000, 0, 0));

            var index = qb.BuildSectionIndex();

            Assert.That(index.Count, Is.EqualTo(2));

            Assert.That(
                index[0x11111111u],
                Is.EqualTo(48));

            Assert.That(
                index[0x22222222u],
                Is.EqualTo(80));

            Assert.That(
                qb.ReadIntegerArray(index[0x11111111u]),
                Is.EqualTo(new[] { 100 }));

            Assert.That(
                qb.ReadIntegerArray(index[0x22222222u]),
                Is.Empty);
        }

		[Test]
		public void BuildIndexAcceptsDuplicateEmptySections()
		{
			var qb = new GHQbReader(CreateQb(
				0x00200C00, 0x11111111,
				0x12345678, 48, 0,
				0x00010000, 0, 0,

				0x00200C00, 0x11111111,
				0x12345678, 80, 0,
				0x00010000, 0, 0,

				0x00200C00, 0x22222222,
				0x12345678, 112, 0,
				0x00010100, 1, 300));

			var index = qb.BuildSectionIndex();

			Assert.That(index.Count, Is.EqualTo(2));

			Assert.That(
				index[0x11111111u],
				Is.EqualTo(48));

			Assert.That(
				qb.ReadIntegerArray(index[0x11111111u]),
				Is.Empty);

			Assert.That(
				index[0x22222222u],
				Is.EqualTo(112));

			Assert.That(
				qb.ReadIntegerArray(index[0x22222222u]),
				Is.EqualTo(new[] { 300 }));
		}

		[TestCase(true)]
		[TestCase(false)]
		public void PreferPopulatedDuplicateSection(bool emptyFirst)
		{
			uint firstType = emptyFirst
				? GHQbReader.TYPE_ARRAY_EMPTY
				: GHQbReader.TYPE_ARRAY_INTEGER;

			uint secondType = emptyFirst
				? GHQbReader.TYPE_ARRAY_INTEGER
				: GHQbReader.TYPE_ARRAY_EMPTY;

			var qb = new GHQbReader(CreateQb(
				0x00200C00, 0x11111111,
				0x12345678, 48, 0,
				firstType,
				emptyFirst ? 0u : 1u,
				emptyFirst ? 0u : 100u,

				0x00200C00, 0x11111111,
				0x12345678, 80, 0,
				secondType,
				emptyFirst ? 1u : 0u,
				emptyFirst ? 100u : 0u));

			var index = qb.BuildSectionIndex();

			Assert.That(index.Count, Is.EqualTo(1));

			Assert.That(
				index[0x11111111u],
				Is.EqualTo(emptyFirst ? 80 : 48));

			Assert.That(
				qb.ReadIntegerArray(index[0x11111111u]),
				Is.EqualTo(new[] { 100 }));
		}

		[Test]
		public void RejectDuplicateEmptySectionsWithDifferentFileKeys()
		{
			var qb = new GHQbReader(CreateQb(
				0x00200C00, 0x11111111,
				0x12345678, 48, 0,
				0x00010000, 0, 0,

				0x00200C00, 0x11111111,
				0x87654321, 80, 0,
				0x00010000, 0, 0));

			Assert.Throws<InvalidDataException>(
				() => qb.BuildSectionIndex());
		}

		[Test]
		public void RejectMalformedDuplicateEmptySection()
		{
			var qb = new GHQbReader(CreateQb(
				0x00200C00, 0x11111111,
				0x12345678, 48, 0,
				0x00010000, 0, 0,

				0x00200C00, 0x11111111,
				0x12345678, 80, 0,
				0x00010000, 0, 1));

			Assert.Throws<InvalidDataException>(
				() => qb.BuildSectionIndex());
		}

        [Test]
        public void RejectTruncatedSection()
        {
            var qb = new GHQbReader(CreateQb(
                0x00200C00, 0x11111111));

            Assert.Throws<InvalidDataException>(
                () => qb.BuildSectionIndex());
        }

		[Test]
		public void NavigateStructWithWideString()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010400, 0x12345678, 64, 0,
				0x00410042,
				0x00430000));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(72));
		}

		[Test]
		public void NavigateStructWithWideStringPadding()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010400, 0x12345678, 64, 0,
				0x00410042,
				0x00000000));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(72));
		}

		[Test]
		public void NavigateStructWithEmptyWideString()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010400, 0x12345678, 64, 0,
				0x00000000));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(68));
		}

		[Test]
		public void RejectUnterminatedWideString()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010400, 0x12345678, 64, 0,
				0x00410042,
				0x00430044));

			Assert.Throws<InvalidDataException>(
				() => qb.GetArrayEndOffset(28));
		}

		[Test]
		public void NavigateStructWithPair()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010500, 0x12345678, 64, 0,
				0x00010000,
				0x3F800000,
				0x40000000));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(76));
		}

		[Test]
		public void NavigateStructWithVector()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010600, 0x12345678, 64, 0,
				0x00010000,
				0x3F800000,
				0x40000000,
				0x40400000));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(80));
		}

		[Test]
		public void NavigateStructWithVectorAndInteger()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,

				0x00010600, 0x11111111, 64, 80,
				0x00010000,
				0x3F800000,
				0x40000000,
				0x40400000,

				0x00010100, 0x22222222, 100, 0));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(96));
		}

		[Test]
		public void RejectTruncatedVector()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010600, 0x12345678, 64, 0,
				0x00010000,
				0x3F800000,
				0x40000000));

			Assert.Throws<InvalidDataException>(
				() => qb.GetArrayEndOffset(28));
		}

		[Test]
		public void RejectTruncatedPair()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010500, 0x12345678, 64, 0,
				0x00010000,
				0x3F800000));

			Assert.Throws<InvalidDataException>(
				() => qb.GetArrayEndOffset(28));
		}

		[Test]
		public void NavigateStructWithIntegerArray()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010C00, 0x12345678, 64, 0,
				0x00010100, 1, 100));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(76));
		}

		[Test]
		public void NavigateStructWithEmptyArray()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010C00, 0x12345678, 64, 0,
				0x00010000, 0, 0));

			Assert.That(
				qb.GetArrayEndOffset(28),
				Is.EqualTo(76));
		}

		[Test]
		public void RejectStructWithTruncatedArray()
		{
			var qb = new GHQbReader(CreateQb(
				0x00010A00, 1, 40,
				0x00000100, 48,
				0x00010C00, 0x12345678, 64, 0,
				0x00010100, 1));

			Assert.Throws<InvalidDataException>(
				() => qb.GetArrayEndOffset(28));
		}

		[Test]
		public void PreferStructArrayOverDuplicateEmptySection()
		{
			var qb = new GHQbReader(CreateQb(
				// Empty section.
				0x00200C00, 0x11111111,
				0x12345678, 48, 0,
				0x00010000, 0, 0,

				// Populated section with the same key.
				0x00200C00, 0x11111111,
				0x12345678, 80, 0,

				// Array of structures.
				0x00010A00, 1, 92,

				// Structure header.
				0x00000100, 100,

				// Integer item.
				0x00010100, 0x22222222, 100, 0));

			var index = qb.BuildSectionIndex();

			Assert.That(index.Count, Is.EqualTo(1));

			Assert.That(
				index[0x11111111u],
				Is.EqualTo(80));

			Assert.That(
				qb.ReadType(index[0x11111111u]),
				Is.EqualTo(0x00010A00u));

			Assert.That(
				qb.GetArrayEndOffset(80),
				Is.EqualTo(116));
		}
    }
}
