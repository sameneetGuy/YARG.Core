
using System;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal sealed class GHTempoMap
    {
        public const int DEFAULT_RESOLUTION = 480;

        private readonly int[] _fretbars;

        public int Resolution { get; }

        public int FretbarCount => _fretbars.Length;

        public GHTempoMap(
            int[] fretbars,
            int resolution = DEFAULT_RESOLUTION)
        {
            if (fretbars == null)
            {
                throw new ArgumentNullException(nameof(fretbars));
            }

            if (fretbars.Length < 2)
            {
                throw new InvalidDataException(
                    "At least two fretbars are required.");
            }

            if (resolution <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resolution));
            }

            if (fretbars[0] != 0)
            {
                throw new NotSupportedException(
                    "Non-zero first fretbars are not supported yet.");
            }

            for (int i = 1; i < fretbars.Length; i++)
            {
                if (fretbars[i] <= fretbars[i - 1])
                {
                    throw new InvalidDataException(
                        "Fretbars must be strictly increasing.");
                }
            }

            _fretbars = (int[])fretbars.Clone();
            Resolution = resolution;
        }

        public int GetBeatDuration(int index)
        {
            if (index < 0 || index >= _fretbars.Length - 1)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _fretbars[index + 1] - _fretbars[index];
        }

        public double GetBpm(int index)
        {
            return 60000.0 / GetBeatDuration(index);
        }

        public long GetTempoMicroseconds(int index)
        {
            return GetBeatDuration(index) * 1000L;
        }

        public long MillisecondsToTicks(int milliseconds)
        {
            if (milliseconds < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(milliseconds));
            }

            int index = Array.BinarySearch(
                _fretbars, milliseconds);

            if (index >= 0)
            {
                return (long)index * Resolution;
            }

            index = ~index - 1;

            if (index >= _fretbars.Length - 1)
            {
                index = _fretbars.Length - 2;
            }

            int duration = GetBeatDuration(index);

            double fraction =
                (double)(milliseconds - _fretbars[index])
                / duration;

            return (long)index * Resolution +
                (long)Math.Round(
                    fraction * Resolution,
                    MidpointRounding.AwayFromZero);
        }

        public double TicksToMilliseconds(long ticks)
        {
            if (ticks < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticks));
            }

            int index = (int)Math.Min(
                ticks / Resolution,
                _fretbars.Length - 2L);

            long relativeTicks =
                ticks - (long)index * Resolution;

            double fraction =
                (double)relativeTicks / Resolution;

            return _fretbars[index] +
                fraction * GetBeatDuration(index);
        }
    }
}
