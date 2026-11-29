using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GaiaGames.Diagnostics.Tests
{
    /// <summary>The whole HUD text (<see cref="HudText"/>) and the built-in Frame group (<see cref="FrameSection"/>).</summary>
    public sealed class HudTextTests
    {
        private DiagnosticsTargets _targets;

        [SetUp]
        public void SetUp()
        {
            // Default targets: frame 16.7 ms, no URP pass limit.
            _targets = ScriptableObject.CreateInstance<DiagnosticsTargets>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_targets);
        }

        [Test]
        public void Build_HeaderQualityThenSectionsInOrder()
        {
            var sections = new List<HudSection> { new TextSection("First"), new TextSection("Second") };

            string text = new HudText().Build("HUD", "Level", _targets, sections, null);

            Assert.That(text, Does.StartWith("HUD\nQuality Level  (frame target 16.70 ms)\n\nFirst"));
            Assert.That(text.IndexOf("Second", System.StringComparison.Ordinal), Is.GreaterThan(text.IndexOf("First", System.StringComparison.Ordinal)));
            Assert.That(text, Does.Not.Contain("CSV recording"));
        }

        [Test]
        public void Build_WithoutTargets_ShowsNoFrameTarget()
        {
            string text = new HudText().Build("HUD", "Level", null, new List<HudSection>(), null);

            Assert.That(text, Is.EqualTo("HUD\nQuality Level"));
        }

        [Test]
        public void Build_WhileRecording_ShowsRowsAndDroppedRowsInRed()
        {
            var logger = new CsvLogger(new[] { "frame" }, 1);
            for (int i = 0; i < 2; i++)
            {
                logger.BeginRow();
                logger.EndRow();
            }

            string text = new HudText().Build("HUD", "Level", null, new List<HudSection>(), logger);

            Assert.That(text, Does.EndWith("\n\nCSV recording 1 / 1 frames, dropped " + HudTextWriter.RedTag + "1" + HudTextWriter.EndColourTag));
        }

        [Test]
        public void FrameSection_ValueOverTarget_IsRed()
        {
            var stats = new FrameStats { CpuFrameMs = 10f, GpuFrameMs = 25f };

            string text = BuildFrame(stats);

            Assert.That(text, Does.StartWith("\n\nFrame\n  FPS "));
            Assert.That(text, Does.Contain("GPU " + HudTextWriter.RedTag + "25.00 ms" + HudTextWriter.EndColourTag));
            Assert.That(text, Does.Contain("CPU 10.00 ms"));
        }

        [Test]
        public void FrameSection_NaNValue_ShowsDash()
        {
            var stats = new FrameStats { CpuMainThreadMs = float.NaN, GcAllocatedInFrameBytes = -1 };

            string text = BuildFrame(stats);

            Assert.That(text, Does.Contain("(main -"));
            Assert.That(text, Does.Contain("GC alloc in frame -"));
        }

        [Test]
        public void FrameSection_GcAllocation_IsRed()
        {
            var stats = new FrameStats { GcAllocatedInFrameBytes = 128 };

            Assert.That(BuildFrame(stats), Does.Contain("GC alloc in frame " + HudTextWriter.RedTag + "128 B" + HudTextWriter.EndColourTag));
        }

        [Test]
        public void FrameSection_Csv_ColumnsFirst_AndWriteDoesNotAllocate()
        {
            using (var sampler = new FrameStatsSampler(4))
            {
                sampler.Sample();
                var section = new FrameSection(sampler);
                var columns = new CsvColumns();
                section.AddCsvColumns(columns);
                Assert.That(columns.ToArray(), Is.EqualTo(new[]
                {
                    "frame", "frameTimeMs", "cpuFrameMs", "cpuMainThreadMs", "cpuRenderThreadMs", "gpuFrameMs", "gcAllocatedInFrameBytes",
                }));

                var logger = new CsvLogger(columns.ToArray(), 4);
                var row = new CsvRow(logger);
                logger.BeginRow();
                section.WriteCsv(row);
                logger.EndRow();

                logger.BeginRow();
                Assert.That(() => section.WriteCsv(row), Is.Not.AllocatingGCMemory());
                logger.EndRow();
            }
        }

        private string BuildFrame(in FrameStats stats)
        {
            var history = new FrameTimeHistory(4);
            history.Add(10f);
            var writer = new HudTextWriter { Targets = _targets };
            FrameSection.AppendText(writer, stats, history);
            return writer.ToString();
        }

        /// <summary>A section that only writes its group title.</summary>
        private sealed class TextSection : HudSection
        {
            private readonly string _title;

            public TextSection(string title)
            {
                _title = title;
            }

            public override void AppendText(HudTextWriter text)
            {
                text.BeginGroup(_title);
            }
        }
    }
}
