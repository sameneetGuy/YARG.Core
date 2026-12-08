using System.Text;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHQbKey
    {
        private const uint POLYNOMIAL = 0xEDB88320;

        public static uint Compute(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(
                value.ToLowerInvariant());

            uint crc = 0xFFFFFFFF;

            foreach (byte valueByte in bytes)
            {
                crc ^= valueByte;

                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0
                        ? (crc >> 1) ^ POLYNOMIAL
                        : crc >> 1;
                }
            }

            return crc;
        }
    }
}