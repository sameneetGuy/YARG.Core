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

		private static readonly int[] MPEG1_LAYER3_BITRATES =
		{
			0, 32, 40, 48, 56, 64, 80, 96,
			112, 128, 160, 192, 224, 256, 320, 0
		};

		public static bool TryGetFrameSize(
			ReadOnlySpan<byte> data,
			out int frameSize)
		{
			frameSize = 0;

			if (data.Length < 4)
				return false;

			if (data[0] != 0xFF ||
				(data[1] & 0xE0) != 0xE0)
			{
				return false;
			}

			int version = (data[1] >> 3) & 3;
			int layer = (data[1] >> 1) & 3;
			int bitrateIndex = (data[2] >> 4) & 15;
			int sampleRateIndex = (data[2] >> 2) & 3;
			int padding = (data[2] >> 1) & 1;
			int channelMode = (data[3] >> 6) & 3;

			if (version != 3 ||
				layer != 1 ||
				bitrateIndex == 0 ||
				bitrateIndex == 15 ||
				sampleRateIndex != 1 ||
				channelMode == 3)
			{
				return false;
			}

			int bitrate = MPEG1_LAYER3_BITRATES[bitrateIndex];

			frameSize = 144000 * bitrate / SampleRate + padding;

			return true;
		}
    }
}
