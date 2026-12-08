namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHPakEntry
    {
        public uint Type { get; }
        public long Offset { get; }
        public uint Size { get; }

        public uint AssetContext { get; }
        public uint FullName { get; }
        public uint Name { get; }
        public uint Parent { get; }
        public uint Flags { get; }

        internal GHPakEntry(
            uint type,
            long offset,
            uint size,
            uint assetContext,
            uint fullName,
            uint name,
            uint parent,
            uint flags)
        {
            Type = type;
            Offset = offset;
            Size = size;
            AssetContext = assetContext;
            FullName = fullName;
            Name = name;
            Parent = parent;
            Flags = flags;
        }
    }
}