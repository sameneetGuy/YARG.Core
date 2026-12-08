namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHFsbHeader
    {
        public uint Version { get; }
        public uint Flags { get; }
        public uint EntryCount { get; }
        public uint HeadersSize { get; }
        public uint DataSize { get; }

        public long DataOffset => 48L + HeadersSize;

        public GHFsbHeader(
            uint version,
            uint flags,
            uint entryCount,
            uint headersSize,
            uint dataSize)
        {
            Version = version;
            Flags = flags;
            EntryCount = entryCount;
            HeadersSize = headersSize;
            DataSize = dataSize;
        }
    }
}
