using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GaiaGames.Diagnostics.Tests
{
    public sealed class UrpPassTimingsTests
    {
        [Test]
        public void Fill_WithoutRendering_GivesNaN_AndDoesNotAllocate()
        {
            using (var passTimings = new UrpPassTimings())
            {
                UrpPassTimes times = UrpPassTimes.NotMeasured;
                passTimings.Fill(ref times);

                Assert.That(float.IsNaN(times.MotionVectorsGpuMs), Is.True, "No motion vectors pass without TAA.");
                Assert.That(() => passTimings.Fill(ref times), Is.Not.AllocatingGCMemory());
            }
        }

        [Test]
        public void TwoInstances_DisposingOne_KeepsTheOtherWorking()
        {
            int before = UrpPassTimings.InstanceCount;
            var first = new UrpPassTimings();
            var second = new UrpPassTimings();
            Assert.That(UrpPassTimings.InstanceCount, Is.EqualTo(before + 2));

            first.Dispose();
            first.Dispose();
            Assert.That(UrpPassTimings.InstanceCount, Is.EqualTo(before + 1), "A second Dispose does nothing.");

            UrpPassTimes times = UrpPassTimes.NotMeasured;
            Assert.DoesNotThrow(() => second.Fill(ref times));
            second.Dispose();
            Assert.That(UrpPassTimings.InstanceCount, Is.EqualTo(before));
        }

        [Test]
        public void UrpPassSection_CsvAndText_WithoutRendering()
        {
            var targets = ScriptableObject.CreateInstance<DiagnosticsTargets>();
            using (var section = new UrpPassSection())
            {
                var columns = new CsvColumns();
                section.AddCsvColumns(columns);
                Assert.That(columns.ToArray(), Is.EqualTo(new[] { "cameraGpuMs", "shadowsGpuMs", "ssaoGpuMs", "depthGpuMs", "colourGpuMs", "motionVectorsGpuMs" }));

                var logger = new CsvLogger(columns.ToArray(), 4);
                var row = new CsvRow(logger);
                section.Sample();
                logger.BeginRow();
                section.WriteCsv(row);
                logger.EndRow();

                logger.BeginRow();
                Assert.That(() =>
                {
                    section.Sample();
                    section.WriteCsv(row);
                }, Is.Not.AllocatingGCMemory());
                logger.EndRow();

                var writer = new HudTextWriter { Targets = targets };
                section.AppendText(writer);
                Assert.That(writer.ToString(), Does.StartWith("\n\nURP passes"));
                Assert.That(writer.ToString(), Does.Contain("motion vectors -"));
            }

            Object.DestroyImmediate(targets);
        }
    }
}
