using System;
using System.Buffers.Binary;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHQbReaderTests
    {
        private static void WriteUInt32(
            byte[] data, int offset, uint value)
        {
            BinaryPrimitives.WriteUInt32BigEndian(
                data.AsSpan(offset, 4), value);
        }

        private static byte[] CreateQb()
        {
            byte[] data = new byte[128];

            WriteUInt32(data, 4, (uint)data.Length);

            return data;
        }

        [Test]
        public void Constructor_ValidatesHeader()
        {
            var reader = new GHQbReader(CreateQb());

            Assert.That(reader.Length, Is.EqualTo(128));

            Assert.That(reader.DeclaredSize,
                Is.EqualTo(128));
        }

        [Test]
        public void Constructor_RejectsTruncatedHeader()
        {
            Assert.Throws<InvalidDataException>(() =>
                new GHQbReader(new byte[12]));
        }

        [Test]
        public void Constructor_RejectsInvalidFileSize()
        {
            byte[] data = CreateQb();

            WriteUInt32(data, 4, 999);

            Assert.Throws<InvalidDataException>(() =>
                new GHQbReader(data));
        }

        [Test]
        public void ReadUInt32_ReadsBigEndian()
        {
            byte[] data = CreateQb();

            WriteUInt32(data, 28, 0x12345678);

            var reader = new GHQbReader(data);

            Assert.That(reader.ReadUInt32(28),
                Is.EqualTo(0x12345678u));
        }

        [Test]
        public void ReadIntegerArray_ReadsEmptyArray()
        {
            byte[] data = CreateQb();

            WriteUInt32(data, 28,
                GHQbReader.TYPE_ARRAY_INTEGER);

            WriteUInt32(data, 32, 0);

            var reader = new GHQbReader(data);

            Assert.That(
                reader.ReadIntegerArray(28),
                Is.Empty);
        }

        [Test]
        public void ReadIntegerArray_ReadsSingleValue()
        {
            byte[] data = CreateQb();

            WriteUInt32(data, 28,
                GHQbReader.TYPE_ARRAY_INTEGER);

            WriteUInt32(data, 32, 1);
            WriteUInt32(data, 36, 500);

            var reader = new GHQbReader(data);

            Assert.That(
                reader.ReadIntegerArray(28),
                Is.EqualTo(new[] { 500 }));
        }

        [Test]
        public void ReadIntegerArray_ReadsMultipleValues()
        {
            byte[] data = CreateQb();

            WriteUInt32(data, 28,
                GHQbReader.TYPE_ARRAY_INTEGER);

            WriteUInt32(data, 32, 3);
            WriteUInt32(data, 36, 64);

            WriteUInt32(data, 64, 0);
            WriteUInt32(data, 68, 500);
            WriteUInt32(data, 72, 1000);

            var reader = new GHQbReader(data);

            Assert.That(
                reader.ReadIntegerArray(28),
                Is.EqualTo(new[] { 0, 500, 1000 }));
        }

        [Test]
        public void ReadIntegerArray_RejectsInvalidPointer()
        {
            byte[] data = CreateQb();

            WriteUInt32(data, 28,
                GHQbReader.TYPE_ARRAY_INTEGER);

            WriteUInt32(data, 32, 3);
            WriteUInt32(data, 36, 9999);

            var reader = new GHQbReader(data);

            Assert.Throws<InvalidDataException>(() =>
                reader.ReadIntegerArray(28));
        }

		[Test]
		public void ReadIntegerArray_RejectsWrongType()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_ARRAY);

			var reader = new GHQbReader(data);

			Assert.That(
				reader.ReadType(28),
				Is.EqualTo(GHQbReader.TYPE_ARRAY_ARRAY));

			Assert.Throws<InvalidDataException>(() =>
				reader.ReadIntegerArray(28));
		}
		
		[Test]
		public void ReadIntegerArrayArray_RejectsWrongType()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_INTEGER);

			WriteUInt32(data, 32, 0);

			var reader = new GHQbReader(data);

			Assert.That(
				reader.ReadType(28),
				Is.EqualTo(GHQbReader.TYPE_ARRAY_INTEGER));

			Assert.Throws<InvalidDataException>(() =>
				reader.ReadIntegerArrayArray(28));
		}
		
		[Test]
		public void ReadIntegerArrayArray_ReadsMultipleChildren()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_ARRAY);

			WriteUInt32(data, 32, 2);
			WriteUInt32(data, 36, 40);

			// Child pointer table
			WriteUInt32(data, 40, 48);
			WriteUInt32(data, 44, 80);

			// First child
			WriteUInt32(data, 48,
				GHQbReader.TYPE_ARRAY_INTEGER);

			WriteUInt32(data, 52, 3);
			WriteUInt32(data, 56, 60);

			WriteUInt32(data, 60, 0);
			WriteUInt32(data, 64, 4);
			WriteUInt32(data, 68, 4);

			// Second child
			WriteUInt32(data, 80,
				GHQbReader.TYPE_ARRAY_INTEGER);

			WriteUInt32(data, 84, 3);
			WriteUInt32(data, 88, 92);

			WriteUInt32(data, 92, 2000);
			WriteUInt32(data, 96, 3);
			WriteUInt32(data, 100, 4);

			var reader = new GHQbReader(data);
			var arrays = reader.ReadIntegerArrayArray(28);

			Assert.That(arrays.Length, Is.EqualTo(2));

			Assert.That(arrays[0],
				Is.EqualTo(new[] { 0, 4, 4 }));

			Assert.That(arrays[1],
				Is.EqualTo(new[] { 2000, 3, 4 }));
		}

		[Test]
		public void ReadIntegerArrayArray_ReadsSingleChild()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_ARRAY);

			WriteUInt32(data, 32, 1);
			WriteUInt32(data, 36, 40);

			WriteUInt32(data, 40,
				GHQbReader.TYPE_ARRAY_INTEGER);

			WriteUInt32(data, 44, 1);
			WriteUInt32(data, 48, 500);

			var reader = new GHQbReader(data);
			var arrays = reader.ReadIntegerArrayArray(28);

			Assert.That(arrays.Length, Is.EqualTo(1));
			Assert.That(arrays[0], Is.EqualTo(new[] { 500 }));
		}

		[Test]
		public void ReadIntegerArrayArray_ReadsEmptyArray()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_ARRAY);

			WriteUInt32(data, 32, 0);

			var reader = new GHQbReader(data);

			Assert.That(
				reader.ReadIntegerArrayArray(28),
				Is.Empty);
		}

		[Test]
		public void ReadIntegerArrayArray_RejectsInvalidPointer()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_ARRAY);

			WriteUInt32(data, 32, 2);
			WriteUInt32(data, 36, 9999);

			var reader = new GHQbReader(data);

			Assert.Throws<InvalidDataException>(() =>
				reader.ReadIntegerArrayArray(28));
		}

		[Test]
		public void ReadIntegerArrayArray_RejectsInvalidChild()
		{
			byte[] data = CreateQb();

			WriteUInt32(data, 28,
				GHQbReader.TYPE_ARRAY_ARRAY);

			WriteUInt32(data, 32, 1);
			WriteUInt32(data, 36, 9999);

			var reader = new GHQbReader(data);

			Assert.Throws<InvalidDataException>(() =>
				reader.ReadIntegerArrayArray(28));
		}

    }
}