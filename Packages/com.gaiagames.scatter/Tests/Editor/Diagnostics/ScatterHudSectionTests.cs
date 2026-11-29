using GaiaGames.Diagnostics;
using NUnit.Framework;
using GaiaGames.Scatter.Diagnostics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GaiaGames.Scatter.Tests.Diagnostics
{
    public sealed class ScatterHudSectionTests
    {
        private ScatterQuality _quality;

        [SetUp]
        public void SetUp()
        {
            // Default budgets: scatter CPU main 0.5 ms, generation 0.4 ms.
            _quality = ScriptableObject.CreateInstance<ScatterQuality>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_quality);
        }

        [Test]
        public void AppendText_ValueOverBudget_IsRed_AndNaNShowsDash()
        {
            ScatterStageTimings timings = ScatterStageTimings.NotMeasured;
            timings.CpuMainMs = 0.8f;
            timings.GenerationGpuMs = 0.1f;
            var section = new ScatterHudSection { Timings = timings, Quality = _quality };

            string text = Build(section);

            Assert.That(text, Does.StartWith("\n\nScatter\n  "));
            Assert.That(text, Does.Contain("CPU main " + HudTextWriter.RedTag + "0.80 ms" + HudTextWriter.EndColourTag));
            Assert.That(text, Does.Contain("generation 0.10 ms"));
            Assert.That(text, Does.Contain("cull -"));
        }

        [Test]
        public void AppendText_WithoutQuality_NothingIsRed()
        {
            ScatterStageTimings timings = ScatterStageTimings.NotMeasured;
            timings.CpuMainMs = 50f;
            var section = new ScatterHudSection { Timings = timings };

            Assert.That(Build(section), Does.Not.Contain(HudTextWriter.RedTag));
        }

        [Test]
        public void AppendText_StatusText_ShownAfterTheTimings()
        {
            var section = new ScatterHudSection { StatusText = "Spike state" };

            string text = Build(section);

            Assert.That(text.IndexOf("Spike state", System.StringComparison.Ordinal), Is.GreaterThan(text.IndexOf("cull", System.StringComparison.Ordinal)));
        }

        [Test]
        public void WriteCsv_WritesItsColumns_AndDoesNotAllocate()
        {
            var columns = new CsvColumns();
            columns.Add("frame");
            var section = new ScatterHudSection();
            section.AddCsvColumns(columns);
            Assert.That(columns.ToArray(), Is.EqualTo(new[] { "frame", "scatterCpuMainMs", "generationGpuMs", "cullGpuMs" }));

            ScatterStageTimings timings = ScatterStageTimings.NotMeasured;
            timings.CullGpuMs = 0.25f;
            section.Timings = timings;
            var logger = new CsvLogger(columns.ToArray(), 4);
            var row = new CsvRow(logger);
            logger.BeginRow();
            section.WriteCsv(row);
            logger.EndRow();

            logger.BeginRow();
            Assert.That(() => section.WriteCsv(row), Is.Not.AllocatingGCMemory());
            logger.EndRow();

            var writer = new System.IO.StringWriter { NewLine = "\n" };
            logger.WriteTo(writer);
            Assert.That(writer.ToString(), Does.StartWith("frame,scatterCpuMainMs,generationGpuMs,cullGpuMs\n,,,0.25\n"));
        }

        private static string Build(ScatterHudSection section)
        {
            var writer = new HudTextWriter();
            section.AppendText(writer);
            return writer.ToString();
        }
    }
}
