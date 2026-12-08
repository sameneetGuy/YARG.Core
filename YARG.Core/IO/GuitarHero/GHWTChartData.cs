
namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHWTChartData
    {
        public int[] Fretbars { get; }

        public int[][] TimeSignatures { get; }

        public GHWTNote[] GuitarExpertNotes { get; }

        public int[][] GuitarExpertStarPower { get; }

        public int[][] GuitarExpertTapping { get; }

        public GHWTChartData(
            int[] fretbars,
            int[][] timeSignatures,
            GHWTNote[] guitarExpertNotes,
            int[][] guitarExpertStarPower,
            int[][] guitarExpertTapping)
        {
            Fretbars = fretbars;
            TimeSignatures = timeSignatures;
            GuitarExpertNotes = guitarExpertNotes;
            GuitarExpertStarPower = guitarExpertStarPower;
            GuitarExpertTapping = guitarExpertTapping;
        }
    }
}
