using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GaiaGames.Diagnostics.Tests
{
    public sealed class FrameStatsSamplerTests
    {
        [Test]
        public void Sample_DoesNotAllocate()
        {
            using (var sampler = new FrameStatsSampler(300))
            {
                sampler.Sample();

                Assert.That(() => sampler.Sample(), Is.Not.AllocatingGCMemory());
                Assert.That(sampler.History.Count, Is.EqualTo(2));
            }
        }
    }
}
