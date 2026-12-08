using System;
using System.IO;
using System.Buffers.Binary;
using System.Text;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    internal static class GHFsbTestData
    {
        public const int FrameSize = 384;
        public const int DataOffset = 128;

        public static byte[] Frame(int stream, int frame)
        {
            var bytes = new byte[FrameSize];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = (byte)((stream * 71 + frame * 37 + i * 13) & 255);
            bytes[0] = 0xFF; bytes[1] = 0xFB;
            bytes[2] = 0x94; bytes[3] = 0x60;
            return bytes;
        }

        public static byte[] ExpectedStream(int stream, int frames)
        {
            var bytes = new byte[frames * FrameSize];
            for (int i = 0; i < frames; i++)
                Frame(stream, i).CopyTo(bytes, i * FrameSize);
            return bytes;
        }

        public static void U32(byte[] data, int offset, uint value) =>
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset, 4), value);
        public static void U16(byte[] data, int offset, ushort value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset, 2), value);

        public static byte[] Create(int streams = 2, int frames = 5)
        {
            int size = streams * frames * FrameSize;
            var data = new byte[DataOffset + size];
            Encoding.ASCII.GetBytes("FSB4").CopyTo(data, 0);
            U32(data, 4, 1); U32(data, 8, 80);
            U32(data, 12, (uint)size); U32(data, 16, 0x40000);
            U32(data, 20, 0x20);
            U16(data, 48, 80);
            Encoding.ASCII.GetBytes("synthetic.wav").CopyTo(data, 50);
            U32(data, 80, (uint)(frames * 1152));
            U32(data, 84, (uint)size);
            U32(data, 92, (uint)(frames * 1152 - 1));
            U32(data, 96, 0x04000200);
            U32(data, 100, 48000);
            U16(data, 110, (ushort)(streams * 2));
            for (int f = 0; f < frames; f++)
                for (int s = 0; s < streams; s++)
                    Frame(s, f).CopyTo(data, DataOffset + (f * streams + s) * FrameSize);
            return data;
        }

        public static void Write(string path, byte[] plain, bool encrypted = false)
        {
            var data = (byte[])plain.Clone();
            if (encrypted)
            {
                // Inverse transform, implemented independently of DecryptFsb4.
                // Key derivation deliberately uses the production key generator.
                var key = GHFsbCrypto.GenerateFsb4Key(Path.GetFileName(path));
                for (int i = 0; i < data.Length; i++)
                {
                    int value = data[i] ^ key[i % key.Length];
                    int reversed = 0;
                    for (int bit = 0; bit < 8; bit++)
                    {
                        reversed = (reversed << 1) | (value & 1);
                        value >>= 1;
                    }
                    data[i] = (byte)reversed;
                }
            }
            File.WriteAllBytes(path, data);
        }
    }
}
