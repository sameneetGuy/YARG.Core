
using System;
using System.IO;
using NUnit.Framework;
using YARG.Core.IO.GuitarHero;

namespace YARG.Core.UnitTests.IO.GuitarHero
{
    public class GHTempoMapTests
    {
        private static GHTempoMap CreateTempoMap()
        {
            return new GHTempoMap(
                new[] { 0, 500, 1000, 1400, 1800 });
        }

        [Test]
        public void GetBpm_HandlesTempoChanges()
        {
            var map = CreateTempoMap();

            Assert.That(map.GetBpm(0), Is.EqualTo(120));
            Assert.That(map.GetBpm(2), Is.EqualTo(150));
        }

        [Test]
        public void GetTempoMicroseconds_ReturnsCorrectTempo()
        {
            var map = CreateTempoMap();

            Assert.That(
                map.GetTempoMicroseconds(0),
                Is.EqualTo(500000));

            Assert.That(
                map.GetTempoMicroseconds(2),
                Is.EqualTo(400000));
        }

        [TestCase(0, 0)]
        [TestCase(250, 240)]
        [TestCase(500, 480)]
        [TestCase(1000, 960)]
        [TestCase(1200, 1200)]
        [TestCase(1400, 1440)]
        [TestCase(1800, 1920)]
        [TestCase(2000, 2160)]
        public void MillisecondsToTicks_ReturnsCorrectPosition(
            int milliseconds, long expected)
        {
            var map = CreateTempoMap();

            Assert.That(
                map.MillisecondsToTicks(milliseconds),
                Is.EqualTo(expected));
        }

        [TestCase(0, 0)]
        [TestCase(240, 250)]
        [TestCase(480, 500)]
        [TestCase(1200, 1200)]
        [TestCase(1920, 1800)]
        [TestCase(2160, 2000)]
        public void TicksToMilliseconds_ReturnsCorrectTime(
            long ticks, double expected)
        {
            var map = CreateTempoMap();

            Assert.That(
                map.TicksToMilliseconds(ticks),
                Is.EqualTo(expected).Within(0.001));
        }

        [Test]
        public void Constructor_RejectsInsufficientFretbars()
        {
            Assert.Throws<InvalidDataException>(() =>
                new GHTempoMap(new[] { 0 }));
        }

        [Test]
        public void Constructor_RejectsDuplicateFretbars()
        {
            Assert.Throws<InvalidDataException>(() =>
                new GHTempoMap(new[] { 0, 500, 500 }));
        }

        [Test]
        public void Constructor_RejectsUnorderedFretbars()
        {
            Assert.Throws<InvalidDataException>(() =>
                new GHTempoMap(new[] { 0, 500, 400 }));
        }

        [Test]
        public void Constructor_RejectsInvalidResolution()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new GHTempoMap(new[] { 0, 500 }, 0));
        }

        [Test]
        public void Constructor_RejectsNonZeroStart()
        {
            Assert.Throws<NotSupportedException>(() =>
                new GHTempoMap(new[] { 100, 600 }));
        }
    }
}
