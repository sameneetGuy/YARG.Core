
using System;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHFsbCryptoTests
    {
        [TestCase("AllNightmareLong_1.fsb.xen",
            "7F98FF87AB74D233D390B7BB")]

        [TestCase("AllNightmareLong_2.fsb.xen",
            "222313E5C9B1C79A7AC2FFF9")]

        [TestCase("AllNightmareLong_3.fsb.xen",
            "4BF15BA68A37DE54B45E8F7A")]

        [TestCase("AllNightmareLong_preview.fsb.xen",
            "A24A9091D4D34DCA40B798C3")]

        public void DecryptFsb4_RecognizesRealHeaders(
            string fileName,
            string encryptedHex)
        {
            byte[] data = Convert.FromHexString(encryptedHex);

            byte[] expected =
            {
                0x46, 0x53, 0x42, 0x34,
                0x01, 0x00, 0x00, 0x00,
                0x50, 0x00, 0x00, 0x00
            };

            byte[] key =
                GHFsbCrypto.GenerateFsb4Key(fileName);

            Assert.That(key.Length, Is.EqualTo(31));

            GHFsbCrypto.DecryptFsb4(data, key);

            Assert.That(data, Is.EqualTo(expected));
        }

        [Test]
        public void GenerateFsb4Key_NormalizesFileName()
        {
            var expected =
                GHFsbCrypto.GenerateFsb4Key("dlc123_1");

            var actual =
                GHFsbCrypto.GenerateFsb4Key(
                    "aDLC123_1.fsb.xen");

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void GenerateFsb4Key_IgnoresCase()
        {
            var expected =
                GHFsbCrypto.GenerateFsb4Key("test_1");

            var actual =
                GHFsbCrypto.GenerateFsb4Key(
                    "TEST_1.FSB.XEN");

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void DecryptFsb4_SupportsPartialReads()
        {
            var original = Convert.FromHexString(
                "7F98FF87AB74D233D390B7BB86B3E89F" +
                "9F3FA8419842D95865468DE357231A1D");

            var key = GHFsbCrypto.GenerateFsb4Key(
                "AllNightmareLong_1.fsb.xen");

            var expected = (byte[])original.Clone();
            var actual = (byte[])original.Clone();

            GHFsbCrypto.DecryptFsb4(expected, key);

            GHFsbCrypto.DecryptFsb4(
                actual.AsSpan(0, 7), key, 0);

            GHFsbCrypto.DecryptFsb4(
                actual.AsSpan(7, 13), key, 7);

            GHFsbCrypto.DecryptFsb4(
                actual.AsSpan(20), key, 20);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void DecryptFsb4_RejectsEmptyKey()
        {
            Assert.Throws<ArgumentException>(() =>
                GHFsbCrypto.DecryptFsb4(
                    new byte[16], Array.Empty<byte>()));
        }

        [Test]
        public void DecryptFsb4_RejectsNegativeOffset()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                GHFsbCrypto.DecryptFsb4(
                    new byte[16], new byte[] { 1 }, -1));
        }
    }
}
