using System;
using System.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTNoteReader
    {
        public static GHWTNote[] Read(int[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            if ((values.Length & 1) != 0)
            {
                throw new InvalidDataException(
                    "GHWT note array must contain pairs of integers.");
            }

            var notes = new GHWTNote[values.Length / 2];

            int previousTime = -1;

            for (int i = 0; i < notes.Length; i++)
            {
                int time = values[i * 2];

                uint data = unchecked(
                    (uint)values[i * 2 + 1]);

                if (time < 0 || time < previousTime)
                {
                    throw new InvalidDataException(
                        "Invalid or unordered GHWT note timestamp.");
                }

                notes[i] = new GHWTNote(time, data);

                previousTime = time;
            }

            return notes;
        }
    }
}