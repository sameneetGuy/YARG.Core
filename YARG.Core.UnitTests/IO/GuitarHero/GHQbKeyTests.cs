using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHQbKeyTests
    {
        [TestCase(".ska", 0x745DCD45u)]
        [TestCase(".qb", 0xA7F505C4u)]
        [TestCase(".qs", 0xCD452536u)]
        [TestCase("allnightmarelong", 0x19345F96u)]
        [TestCase("AllNightmareLong", 0x19345F96u)]
        public void Compute_ReturnsExpectedChecksum(
            string value, uint expected)
        {
            Assert.That(
                GHQbKey.Compute(value),
                Is.EqualTo(expected));
        }
    }
}