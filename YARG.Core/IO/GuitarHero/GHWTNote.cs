namespace YARG.Core.IO.GuitarHero
{
    internal readonly struct GHWTNote
    {
        public int Time { get; }
        public int Duration { get; }

        public byte FretMask { get; }
        public bool IsHopo { get; }

        public uint AdditionalFlags { get; }
        public uint RawData { get; }

        public bool Green => (FretMask & 0x01) != 0;
        public bool Red => (FretMask & 0x02) != 0;
        public bool Yellow => (FretMask & 0x04) != 0;
        public bool Blue => (FretMask & 0x08) != 0;
        public bool Orange => (FretMask & 0x10) != 0;
        public bool Open => (FretMask & 0x20) != 0;

        public GHWTNote(int time, uint data)
        {
            Time = time;
            RawData = data;

            Duration = (int)(data & 0xFFFFu);
            FretMask = (byte)((data >> 16) & 0x3Fu);
            IsHopo = (data & 0x00400000u) != 0;

            AdditionalFlags = data >> 23;
        }
    }
}
