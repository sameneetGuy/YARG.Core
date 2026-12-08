using System;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHMp3FrameReaderTests
    {
        [TestCase("FFFB9460")]
        [TestCase("FFFB9440")]
        [TestCase("FFFB9400")]
        [TestCase("FFFB9480")]
        public void AcceptsSupportedFrames(string hex)
        {
            Assert.That(
                GHMp3FrameReader.IsSupportedFrame(
                    Convert.FromHexString(hex)),
                Is.True);
        }

        [TestCase("")]
        [TestCase("FFFB94")]
        [TestCase("00000000")]
        [TestCase("FFF39460")]
        [TestCase("FFFD9460")]
        [TestCase("FFFB8460")]
        [TestCase("FFFB9060")]
        [TestCase("FFFB9660")]
        [TestCase("FFFB94C0")]
        public void RejectsUnsupportedFrames(string hex)
        {
            Assert.That(
                GHMp3FrameReader.IsSupportedFrame(
                    Convert.FromHexString(hex)),
                Is.False);
        }
        [TestCase("FFFB1460", 96)]
        [TestCase("FFFB2460", 120)]
        [TestCase("FFFB3460", 144)]
        [TestCase("FFFB4460", 168)]
        [TestCase("FFFB5460", 192)]
        [TestCase("FFFB6460", 240)]
        [TestCase("FFFB7460", 288)]
        [TestCase("FFFB8460", 336)]
        [TestCase("FFFB9460", 384)]
        [TestCase("FFFBA460", 480)]
        [TestCase("FFFBB460", 576)]
        [TestCase("FFFBC460", 672)]
        [TestCase("FFFBD460", 768)]
        [TestCase("FFFBE460", 960)]
        [TestCase("FFFB9660", 385)]
        public void TryGetFrameSize_AcceptsSupportedBitrates(string hex, int expected)
        {
            Assert.That(GHMp3FrameReader.TryGetFrameSize(Convert.FromHexString(hex), out int size), Is.True);
            Assert.That(size, Is.EqualTo(expected));
        }

        [TestCase("")]
        [TestCase("FFFB94")]
        [TestCase("00000000")]
        [TestCase("FFF39460")]
        [TestCase("FFFD9460")]
        [TestCase("FFFB9060")]
        [TestCase("FFFB94C0")]
        [TestCase("FFFB0460")]
        [TestCase("FFFBF460")]
        public void TryGetFrameSize_RejectsInvalidHeaders(string hex)
        {
            Assert.That(GHMp3FrameReader.TryGetFrameSize(Convert.FromHexString(hex), out int size), Is.False);
            Assert.That(size, Is.Zero);
        }
    }
}
