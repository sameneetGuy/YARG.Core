using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHQbReader
    {
        public const int HEADER_SIZE = 28;

        public const uint TYPE_SECTION_ARRAY = 0x00200C00;
		public const uint TYPE_ARRAY_EMPTY = 0x00010000;
        public const uint TYPE_ARRAY_INTEGER = 0x00010100;
        public const uint TYPE_ARRAY_ARRAY = 0x00010C00;
		public const uint TYPE_ARRAY_STRUCT = 0x00010A00;

		private const uint TYPE_STRUCT_HEADER = 0x00000100;

		private const uint TYPE_STRUCT_ITEM_INTEGER = 0x00010100;
		private const uint TYPE_STRUCT_ITEM_FLOAT = 0x00010200;
		private const uint TYPE_STRUCT_ITEM_STRING = 0x00010300;
		private const uint TYPE_STRUCT_ITEM_WIDE_STRING = 0x00010400;
		private const uint TYPE_STRUCT_ITEM_ARRAY = 0x00010C00;
		private const uint TYPE_STRUCT_ITEM_PAIR = 0x00010500;
		private const uint TYPE_STRUCT_ITEM_VECTOR = 0x00010600;
		private const uint TYPE_STRUCT_ITEM_STRUCT = 0x00010A00;
		private const uint TYPE_STRUCT_ITEM_KEY = 0x00010D00;
		private const uint TYPE_STRUCT_ITEM_KEY_STRING = 0x00011A00;
		private const uint TYPE_STRUCT_ITEM_KEY_QS = 0x00011C00;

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
            uint type = ReadType(offset);

			if (type == TYPE_ARRAY_EMPTY)
			{
				ValidateRange(offset, 12);

				if (ReadUInt32(offset + 4) != 0 ||
					ReadUInt32(offset + 8) != 0)
				{
					throw new InvalidDataException(
						"Invalid empty QB array.");
				}

				return Array.Empty<int>();
			}

			if (type != TYPE_ARRAY_INTEGER)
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
			uint type = ReadType(offset);

			if (type == TYPE_ARRAY_EMPTY)
			{
				ValidateRange(offset, 12);

				if (ReadUInt32(offset + 4) != 0 ||
					ReadUInt32(offset + 8) != 0)
				{
					throw new InvalidDataException(
						"Invalid empty QB array.");
				}

				return Array.Empty<int[]>();
			}

			if (type != TYPE_ARRAY_ARRAY)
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

		public IReadOnlyDictionary<uint, int> BuildSectionIndex()
		{
			var sections = new Dictionary<uint, int>();

			int offset = HEADER_SIZE;

			while (offset < Length)
			{
				ValidateRange(offset, 20);

				uint type = ReadUInt32(offset);
				uint key = ReadUInt32(offset + 4);
				uint fileKey = ReadUInt32(offset + 8);

				if (type != TYPE_SECTION_ARRAY)
				{
					throw new NotSupportedException(
						$"Unsupported QB section type " +
						$"0x{type:X8} at 0x{offset:X}.");
				}

				uint reserved = ReadUInt32(offset + 16);

				if (reserved != 0)
				{
					throw new InvalidDataException(
						$"Unexpected QB section reserved value " +
						$"at 0x{offset:X}.");
				}

				int dataOffset = ReadForwardPointer(
					offset + 12, offset + 20);

				if (dataOffset != offset + 20)
				{
					throw new NotSupportedException(
						$"Non-contiguous QB section data " +
						$"at 0x{offset:X}.");
				}

				int nextOffset = GetArrayEndOffset(dataOffset);

				if (nextOffset <= offset ||
					nextOffset > Length ||
					(nextOffset & 3) != 0)
				{
					throw new InvalidDataException(
						$"Invalid QB section end " +
						$"at 0x{offset:X}.");
				}

				if (sections.TryGetValue(key, out int existingOffset))
				{
					uint existingType = ReadType(existingOffset);
					uint currentType = ReadType(dataOffset);

					uint existingFileKey =
						ReadUInt32(existingOffset - 12);

					bool existingEmpty =
						existingType == TYPE_ARRAY_EMPTY;

					bool currentEmpty =
						currentType == TYPE_ARRAY_EMPTY;

					if (existingFileKey != fileKey)
					{
						throw new InvalidDataException(
							$"Duplicate QB section key 0x{key:X8} " +
							"with different file keys.");
					}

					if (existingEmpty && currentEmpty)
					{
						// Both sections are empty.
						// Keep the first occurrence.
					}
					else if (existingEmpty && !currentEmpty)
					{
						// Prefer the populated section.
						sections[key] = dataOffset;
					}
					else if (!existingEmpty && currentEmpty)
					{
						// Keep the populated section already indexed.
					}
					else
					{
						throw new InvalidDataException(
							$"Conflicting populated QB sections " +
							$"for key 0x{key:X8}.");
					}
				}
				else
				{
					sections.Add(key, dataOffset);
				}

				offset = nextOffset;
			}

			if (offset != Length)
			{
				throw new InvalidDataException(
					"QB section index did not reach the end.");
			}

			return sections;
		}

		public int GetArrayEndOffset(int offset)
		{
			return GetArrayEndOffset(offset, 0);
		}

		private int GetArrayEndOffset(int offset, int depth)
		{
			if (depth > 32)
			{
				throw new InvalidDataException(
					"QB array nesting limit exceeded.");
			}

			ValidateRange(offset, 12);

			uint type = ReadType(offset);
			uint count = ReadUInt32(offset + 4);

			switch (type)
			{
				case TYPE_ARRAY_EMPTY:
				{
					if (count != 0 ||
						ReadUInt32(offset + 8) != 0)
					{
						throw new InvalidDataException(
							"Invalid empty QB array.");
					}

					return offset + 12;
				}

				case TYPE_ARRAY_INTEGER:
				{
					if (count <= 1)
					{
						return offset + 12;
					}

					int pointer = ReadForwardPointer(
						offset + 8, offset + 12);

					if (count > int.MaxValue / 4)
					{
						throw new InvalidDataException(
							"Invalid QB integer array size.");
					}

					int size = (int)count * 4;

					ValidateRange(pointer, size);

					return pointer + size;
				}

				case TYPE_ARRAY_ARRAY:
				{
					if (count == 0)
					{
						return offset + 12;
					}

					int pointer = ReadForwardPointer(
						offset + 8, offset + 12);

					if (count == 1)
					{
						return GetArrayEndOffset(
							pointer, depth + 1);
					}

					if (count > int.MaxValue / 4)
					{
						throw new InvalidDataException(
							"Invalid QB nested array size.");
					}

					int tableSize = (int)count * 4;

					ValidateRange(pointer, tableSize);

					int tableEnd = pointer + tableSize;
					int end = tableEnd;

					for (int i = 0; i < (int)count; i++)
					{
						int child = ReadForwardPointer(
							pointer + i * 4, end);

						end = GetArrayEndOffset(
							child, depth + 1);
					}

					return end;
				}

				case TYPE_ARRAY_STRUCT:
				{
					if (count == 0)
					{
						return offset + 12;
					}

					int pointer = ReadForwardPointer(
						offset + 8, offset + 12);

					if (count == 1)
					{
						return GetStructEndOffset(
							pointer, depth + 1);
					}

					if (count > int.MaxValue / 4)
					{
						throw new InvalidDataException(
							"Invalid QB struct array size.");
					}

					int tableSize = (int)count * 4;

					ValidateRange(pointer, tableSize);

					int end = pointer + tableSize;

					for (int i = 0; i < (int)count; i++)
					{
						int child = ReadForwardPointer(
							pointer + i * 4, end);

						end = GetStructEndOffset(
							child, depth + 1);
					}

					return end;
				}

				default:
					throw new NotSupportedException(
						$"Unsupported QB array type " +
						$"0x{type:X8} at 0x{offset:X}.");
			}
		}

		private int GetStructEndOffset(
			int offset, int depth)
		{
			if (depth > 32)
			{
				throw new InvalidDataException(
					"QB struct nesting limit exceeded.");
			}

			ValidateRange(offset, 8);

			if (ReadUInt32(offset) != TYPE_STRUCT_HEADER)
			{
				throw new InvalidDataException(
					$"Invalid QB struct header at 0x{offset:X}.");
			}

			int end = offset + 8;

			uint firstItem = ReadUInt32(offset + 4);

			if (firstItem == 0)
			{
				return end;
			}

			int itemOffset = ReadForwardPointer(
				offset + 4, end);

			while (true)
			{
				ValidateRange(itemOffset, 16);

				uint itemType = ReadUInt32(itemOffset);
				uint nextItem = ReadUInt32(itemOffset + 12);

				end = itemOffset + 16;

				switch (itemType)
				{
					case TYPE_STRUCT_ITEM_INTEGER:
					case TYPE_STRUCT_ITEM_FLOAT:
					case TYPE_STRUCT_ITEM_KEY:
					case TYPE_STRUCT_ITEM_KEY_STRING:
					case TYPE_STRUCT_ITEM_KEY_QS:
					{
						// Value is stored directly in the item.
						break;
					}

					case TYPE_STRUCT_ITEM_STRING:
					{
						int stringOffset = ReadForwardPointer(
							itemOffset + 8, end);

						end = GetStringEndOffset(stringOffset);

						break;
					}

					case TYPE_STRUCT_ITEM_WIDE_STRING:
					{
						int stringOffset = ReadForwardPointer(
							itemOffset + 8, end);

						end = GetWideStringEndOffset(stringOffset);

						break;
					}

					case TYPE_STRUCT_ITEM_PAIR:
					case TYPE_STRUCT_ITEM_VECTOR:
					{
						int tupleOffset = ReadForwardPointer(
							itemOffset + 8, end);

						int componentCount =
							itemType == TYPE_STRUCT_ITEM_PAIR ? 2 : 3;

						end = GetFloatTupleEndOffset(
							tupleOffset, componentCount);

						break;
					}

					case TYPE_STRUCT_ITEM_ARRAY:
					{
						int arrayOffset = ReadForwardPointer(
							itemOffset + 8, end);

						end = GetArrayEndOffset(
							arrayOffset, depth + 1);

						break;
					}

					case TYPE_STRUCT_ITEM_STRUCT:
					{
						int childOffset = ReadForwardPointer(
							itemOffset + 8, end);

						end = GetStructEndOffset(
							childOffset, depth + 1);

						break;
					}

					default:
						throw new NotSupportedException(
							$"Unsupported QB struct item type " +
							$"0x{itemType:X8} at 0x{itemOffset:X}.");
				}

				if (nextItem == 0)
				{
					return end;
				}

				itemOffset = ReadForwardPointer(
					itemOffset + 12, end);
			}
		}

		private int GetStringEndOffset(int offset)
		{
			ValidateRange(offset, 1);

			int position = offset;

			while (position < _data.Length)
			{
				if (_data[position++] == 0)
				{
					// QB strings are aligned to four bytes.
					int padding = (4 - (position & 3)) & 3;

					ValidateRange(position, padding);

					return position + padding;
				}
			}

			throw new InvalidDataException(
				$"Unterminated QB string at 0x{offset:X}.");
		}

		private int GetWideStringEndOffset(int offset)
		{
			ValidateRange(offset, 2);

			int position = offset;

			while (position <= _data.Length - 2)
			{
				ushort character =
					BinaryPrimitives.ReadUInt16BigEndian(
						_data.AsSpan(position, 2));

				position += 2;

				if (character == 0)
				{
					// QB strings are aligned to four bytes.
					int padding = (4 - (position & 3)) & 3;

					ValidateRange(position, padding);

					return position + padding;
				}
			}

			throw new InvalidDataException(
				$"Unterminated QB wide string at 0x{offset:X}.");
		}

		private int GetFloatTupleEndOffset(
			int offset, int componentCount)
		{
			if (componentCount != 2 &&
				componentCount != 3)
			{
				throw new ArgumentOutOfRangeException(
					nameof(componentCount));
			}

			// Four-byte tuple header followed by
			// two or three 32-bit floating-point values.
			int size = 4 + componentCount * 4;

			ValidateRange(offset, size);

			return offset + size;
		}

		private int ReadForwardPointer(
			int offset, int minimum)
		{
			uint pointer = ReadUInt32(offset);

			if (pointer > int.MaxValue ||
				pointer < (uint)minimum ||
				(pointer & 3u) != 0)
			{
				throw new InvalidDataException(
					$"Invalid QB pointer at 0x{offset:X}.");
			}

			ValidateRange((int)pointer, 4);

			return (int)pointer;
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