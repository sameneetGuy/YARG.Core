namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHFsbSample
    {
        public ushort HeaderSize { get; }
        public string Name { get; }
        public uint SampleCount { get; }
        public uint CompressedSize { get; }
        public uint LoopStart { get; }
        public uint LoopEnd { get; }
        public uint Mode { get; }
        public uint SampleRate { get; }
        public ushort Channels { get; }

        public int StreamCount => Channels / 2;

        public bool IsXma =>
            (Mode & 0x01000000u) != 0;

        public double Duration =>
            (double)SampleCount / SampleRate;

        public GHFsbSample(
            ushort headerSize,
            string name,
            uint sampleCount,
            uint compressedSize,
            uint loopStart,
            uint loopEnd,
            uint mode,
            uint sampleRate,
            ushort channels)
        {
            HeaderSize = headerSize;
            Name = name;
            SampleCount = sampleCount;
            CompressedSize = compressedSize;
            LoopStart = loopStart;
            LoopEnd = loopEnd;
            Mode = mode;
            SampleRate = sampleRate;
            Channels = channels;
        }
    }
}
