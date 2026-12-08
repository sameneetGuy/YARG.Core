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
    }
}
