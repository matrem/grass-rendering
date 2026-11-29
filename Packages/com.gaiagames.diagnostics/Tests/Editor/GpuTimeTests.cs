using NUnit.Framework;

namespace GaiaGames.Diagnostics.Tests
{
    public sealed class GpuTimeTests
    {
        [Test]
        public void MeasuredOrNaN_KeepsATimeAboveZero()
        {
            Assert.That(GpuTime.MeasuredOrNaN(4.25), Is.EqualTo(4.25f));
            Assert.That(GpuTime.MeasuredOrNaN(0.001), Is.EqualTo(0.001f));
        }

        [Test]
        public void MeasuredOrNaN_TurnsZeroIntoNaN()
        {
            // FrameTimingManager reports 0 for a frame whose GPU timing it did not get.
            Assert.That(GpuTime.MeasuredOrNaN(0.0), Is.NaN);
        }

        [Test]
        public void MeasuredOrNaN_TurnsNegativeAndNaNIntoNaN()
        {
            Assert.That(GpuTime.MeasuredOrNaN(-1.0), Is.NaN);
            Assert.That(GpuTime.MeasuredOrNaN(double.NaN), Is.NaN);
        }
    }
}
