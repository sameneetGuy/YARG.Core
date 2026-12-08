using System;
using System.Buffers.Binary;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHQbReader
    {
        public const int HEADER_SIZE = 28;

        public const uint TYPE_SECTION_ARRAY = 0x00200C00;
        public const uint TYPE_ARRAY_INTEGER = 0x00010100;
        public const uint TYPE_ARRAY_ARRAY = 0x00010C00;

        private readonly byte[] _data;

        public int Length => _data.Length;
        public uint DeclaredSize { get; }

        public GHQbReader(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Length < HEADER_SIZE)
            {
                throw new InvalidDataException(
                    "QB header is incomplete.");
            }

            _data = data;

            DeclaredSize = ReadUInt32(4);

            if (DeclaredSize != data.Length)
            {
                throw new InvalidDataException(
                    "QB declared size does not match file size.");
            }
        }

        public uint ReadUInt32(int offset)
        {
            ValidateRange(offset, 4);

            return BinaryPrimitives.ReadUInt32BigEndian(
                _data.AsSpan(offset, 4));
        }

        public int ReadInt32(int offset)
        {
            return unchecked((int)ReadUInt32(offset));
        }

        public uint ReadType(int offset)
        {
            return ReadUInt32(offset);
        }

        public int[] ReadIntegerArray(int offset)
        {
            if (ReadType(offset) != TYPE_ARRAY_INTEGER)
            {
                throw new InvalidDataException(
                    $"Expected integer array at 0x{offset:X}.");
            }

            ValidateRange(offset, 8);

            uint count = ReadUInt32(offset + 4);

            if (count == 0)
            {
                return Array.Empty<int>();
            }

            ValidateRange(offset, 12);

            if (count == 1)
            {
                return new[] { ReadInt32(offset + 8) };
            }

            uint pointer = ReadUInt32(offset + 8);

            if (pointer > int.MaxValue ||
                count > int.MaxValue / 4)
            {
                throw new InvalidDataException(
                    "Invalid QB array size or pointer.");
            }

            int dataOffset = (int)pointer;
            int byteCount = (int)count * 4;

            ValidateRange(dataOffset, byteCount);

            var result = new int[(int)count];

            for (int i = 0; i < result.Length; i++)
            {
                result[i] = ReadInt32(dataOffset + i * 4);
            }

            return result;
        }
		
		
		public int[][] ReadIntegerArrayArray(int offset)
		{
			if (ReadType(offset) != TYPE_ARRAY_ARRAY)
			{
				throw new InvalidDataException(
					$"Expected nested array at 0x{offset:X}.");
			}

			ValidateRange(offset, 8);

			uint count = ReadUInt32(offset + 4);

			if (count == 0)
			{
				return Array.Empty<int[]>();
			}

			ValidateRange(offset, 12);

			uint pointer = ReadUInt32(offset + 8);

			if (pointer > int.MaxValue ||
				count > int.MaxValue / 4)
			{
				throw new InvalidDataException(
					"Invalid nested array size or pointer.");
			}

			int dataOffset = (int)pointer;

			if (count == 1)
			{
				return new[]
				{
					ReadIntegerArray(dataOffset)
				};
			}

			ValidateRange(dataOffset, (int)count * 4);

			var result = new int[(int)count][];

			for (int i = 0; i < result.Length; i++)
			{
				uint childPointer = ReadUInt32(
					dataOffset + i * 4);

				if (childPointer > int.MaxValue)
				{
					throw new InvalidDataException(
						"Invalid QB child array pointer.");
				}

				result[i] = ReadIntegerArray(
					(int)childPointer);
			}

			return result;
		}


        private void ValidateRange(int offset, int size)
        {
            if (offset < 0 ||
                size < 0 ||
                offset > _data.Length ||
                size > _data.Length - offset)
            {
                throw new InvalidDataException(
                    $"QB read exceeds file boundaries at 0x{offset:X}.");
            }
        }
    }
}