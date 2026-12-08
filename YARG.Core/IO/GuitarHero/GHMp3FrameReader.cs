using System;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHMp3FrameReader
    {
        public const int FrameSize = 384;
        public const int SamplesPerFrame = 1152;
        public const int SampleRate = 48000;
        public const int BitRate = 128000;

        public static bool IsSupportedFrame(
            ReadOnlySpan<byte> data)
        {
            if (data.Length < 4)
            {
                return false;
            }

            if (data[0] != 0xFF ||
                (data[1] & 0xE0) != 0xE0)
            {
                return false;
            }

            int version = (data[1] >> 3) & 3;
            int layer = (data[1] >> 1) & 3;
            int bitrate = (data[2] >> 4) & 15;
            int sampleRate = (data[2] >> 2) & 3;
            int padding = (data[2] >> 1) & 1;
            int channelMode = (data[3] >> 6) & 3;

            return version == 3 &&
                   layer == 1 &&
                   bitrate == 9 &&
                   sampleRate == 1 &&
                   padding == 0 &&
                   channelMode != 3;
        }
    }
}
