using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GaiaGames.Diagnostics.Tests.PlayMode
{
    public sealed class DebugHudTests
    {
        private const int FramesToWait = 5;

        // Frame columns (7) + URP passes columns (6), the built-in sections of a HUD with default settings.
        private const int BuiltInColumnCount = 13;

        private GameObject _hudObject;
        private PanelSettings _panelSettings;
        private ThemeStyleSheet _theme;
        private VisualElement _panelRoot;
        private string _csvPath;

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_hudObject);
            Object.Destroy(_panelSettings);
            Object.Destroy(_theme);
            _panelRoot = null;
            if (_csvPath != null)
            {
                File.Delete(_csvPath);
                _csvPath = null;
            }
        }

        [UnityTest]
        public IEnumerator Hud_AttachesLabel_WhenPanelLoadedBeforeHud()
        {
            _hudObject = new GameObject("DebugHud");
            PanelRenderer panelRenderer = _hudObject.AddComponent<PanelRenderer>();
            panelRenderer.panelSettings = CreatePanelSettings();
            yield return null;

            _hudObject.AddComponent<DebugHud>();
            yield return WaitFrames();

            AssertHudLabelShown(panelRenderer);
        }

        [UnityTest]
        public IEnumerator Hud_AttachesLabel_WhenPanelLoadedAfterHud()
        {
            _hudObject = new GameObject("DebugHud");
            _hudObject.AddComponent<DebugHud>();
            yield return null;

            PanelRenderer panelRenderer = _hudObject.GetComponent<PanelRenderer>();
            panelRenderer.panelSettings = CreatePanelSettings();
            yield return WaitFrames();

            AssertHudLabelShown(panelRenderer);
        }

        [UnityTest]
        public IEnumerator Hud_SamplesFrames()
        {
            DebugHud hud = CreateHud();

            yield return WaitFrames();

            Assert.That(hud.Sampler.History.Count, Is.GreaterThan(0));
            Assert.That(hud.Sampler.Latest.FrameTimeMs, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator Hud_ReattachesLabel_AfterDisableAndEnable()
        {
            PanelRenderer panelRenderer = CreateHudWithPanel(out DebugHud hud);
            yield return WaitFrames();

            hud.enabled = false;
            yield return null;
            Assert.That(panelRenderer.enabled, Is.False, "A disabled HUD turns its panel off.");
            Assert.That(hud.IsMeasuring, Is.False);

            hud.enabled = true;
            yield return WaitFrames();
            AssertHudLabelShown(panelRenderer);
        }

        [UnityTest]
        public IEnumerator Hud_VisibleFalse_HidesLabel_AndShowsItAgain()
        {
            PanelRenderer panelRenderer = CreateHudWithPanel(out DebugHud hud);
            yield return WaitFrames();
            Label label = GetPanelRoot(panelRenderer).Q<Label>();

            hud.Visible = false;
            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(panelRenderer.enabled, Is.False, "A hidden HUD turns its panel off.");
            yield return WaitFrames();

            hud.Visible = true;
            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(panelRenderer.enabled, Is.True);
            yield return WaitFrames();
            AssertHudLabelShown(panelRenderer);
        }

        [UnityTest]
        public IEnumerator Hud_Hidden_Sleeps_AndReleasesEverything()
        {
            DebugHud hud = CreateHud();
            var section = new CountingSection("Custom group");
            hud.Register(section);
            yield return WaitFrames();
            Assert.That(section.IsActive, Is.True);
            Assert.That(UrpPassTimings.InstanceCount, Is.EqualTo(1), "The HUD measures the URP passes while shown.");

            hud.Visible = false;
            Assert.That(hud.IsMeasuring, Is.False);
            Assert.That(hud.Sampler, Is.Null, "Frame sampler released.");
            Assert.That(UrpPassTimings.InstanceCount, Is.EqualTo(0), "URP pass recorders released.");
            Assert.That(section.IsActive, Is.False);
            Assert.That(section.DeactivatedCount, Is.EqualTo(1));
            int samples = section.SampleCount;
            yield return WaitFrames();
            Assert.That(section.SampleCount, Is.EqualTo(samples), "A sleeping HUD does not sample its sections.");

            hud.Visible = true;
            Assert.That(hud.IsMeasuring, Is.True);
            Assert.That(section.ActivatedCount, Is.EqualTo(2));
            yield return WaitFrames();
            Assert.That(section.SampleCount, Is.GreaterThan(samples));
            Assert.That(hud.Sampler.History.Count, Is.LessThanOrEqualTo(FramesToWait + 1), "The history restarts.");
        }

        [UnityTest]
        public IEnumerator Hud_RecordingWhileHidden_Measures_ThenSleeps()
        {
            PanelRenderer panelRenderer = CreateHudWithPanel(out DebugHud hud);
            var section = new CountingSection("Custom group");
            hud.Register(section);
            hud.Visible = false;
            yield return null;
            Assert.That(section.IsActive, Is.False);

            hud.StartRecording();
            Assert.That(hud.IsMeasuring, Is.True);
            Assert.That(section.IsActive, Is.True);
            Assert.That(panelRenderer.enabled, Is.False, "Recording does not show the panel.");
            yield return WaitFrames();
            hud.StopRecording();

            Assert.That(hud.IsMeasuring, Is.False, "Hidden again once the recording stops.");
            Assert.That(section.IsActive, Is.False);
            AssertCsvWritten(hud.LastCsvPath, BuiltInColumnCount + 1);
        }

        [UnityTest]
        public IEnumerator Hud_SectionRegisteredWhileAsleep_IsActivatedWhenShown()
        {
            DebugHud hud = CreateHud();
            hud.Visible = false;
            yield return null;

            var section = new CountingSection("Custom group");
            hud.Register(section);
            Assert.That(section.IsActive, Is.False);

            hud.Visible = true;
            Assert.That(section.IsActive, Is.True);

            hud.Unregister(section);
            Assert.That(section.IsActive, Is.False, "Unregister deactivates.");
        }

        [UnityTest]
        public IEnumerator Hud_Tick_WhileAsleep_DoesNotAllocate()
        {
            DebugHud hud = CreateHud();
            hud.Register(new CountingSection("Custom group"));
            hud.Visible = false;
            yield return null;
            hud.Tick();

            Assert.That(() => hud.Tick(), Is.Not.AllocatingGCMemory());
        }

        [UnityTest]
        public IEnumerator Hud_RegisteredSection_IsShownAfterTheBuiltInGroups()
        {
            PanelRenderer panelRenderer = CreateHudWithPanel(out DebugHud hud);
            var section = new CountingSection("Custom group");
            hud.Register(section);
            yield return WaitFrames();

            string text = GetPanelRoot(panelRenderer).Q<Label>().text;
            Assert.That(text, Does.Contain("Custom group"));
            Assert.That(text.IndexOf("Custom group", System.StringComparison.Ordinal), Is.GreaterThan(text.IndexOf("URP passes", System.StringComparison.Ordinal)));
            Assert.That(section.SampleCount, Is.GreaterThanOrEqualTo(FramesToWait - 1), "Sample is called every frame.");

            hud.Unregister(section);
            hud.Visible = true; // Forces a refresh on the next frame.
            yield return WaitFrames();
            Assert.That(GetPanelRoot(panelRenderer).Q<Label>().text, Does.Not.Contain("Custom group"));
        }

        [UnityTest]
        public IEnumerator Hud_StopRecording_WritesCsv_WithTheSectionColumns()
        {
            DebugHud hud = CreateHud();
            var section = new CountingSection("Custom group");
            hud.Register(section);
            yield return null;

            hud.StartRecording();
            yield return WaitFrames();
            hud.StopRecording();

            string[] lines = AssertCsvWritten(hud.LastCsvPath, BuiltInColumnCount + 1);
            Assert.That(lines[0], Does.StartWith("frame,frameTimeMs,"));
            Assert.That(lines[0], Does.EndWith(",customCount"));
            Assert.That(lines[1], Does.Not.EndWith(","), "The section wrote its cell: " + lines[1]);
        }

        [UnityTest]
        public IEnumerator Hud_SectionRegisteredWhileRecording_JoinsTheNextRecording()
        {
            DebugHud hud = CreateHud();
            yield return null;

            hud.StartRecording();
            hud.Register(new CountingSection("Custom group"));
            yield return WaitFrames();
            hud.StopRecording();
            AssertCsvWritten(hud.LastCsvPath, BuiltInColumnCount);
            File.Delete(hud.LastCsvPath);

            hud.StartRecording();
            yield return WaitFrames();
            hud.StopRecording();
            AssertCsvWritten(hud.LastCsvPath, BuiltInColumnCount + 1);
        }

        [UnityTest]
        public IEnumerator Hud_SectionUnregisteredWhileRecording_LeavesItsColumnEmpty()
        {
            DebugHud hud = CreateHud();
            var section = new CountingSection("Custom group");
            hud.Register(section);
            yield return null;

            hud.StartRecording();
            yield return WaitFrames();
            hud.Unregister(section);
            yield return WaitFrames();
            hud.StopRecording();

            string[] lines = AssertCsvWritten(hud.LastCsvPath, BuiltInColumnCount + 1);
            Assert.That(lines[lines.Length - 1], Does.EndWith(","), "No cell after Unregister.");
        }

        [UnityTest]
        public IEnumerator Hud_DisabledWhileRecording_WritesCsv()
        {
            DebugHud hud = CreateHud();
            yield return null;

            hud.StartRecording();
            yield return WaitFrames();
            hud.enabled = false;

            Assert.That(hud.IsRecording, Is.False);
            AssertCsvWritten(hud.LastCsvPath, BuiltInColumnCount);
        }

        [UnityTest]
        public IEnumerator Hud_Tick_WhileRecordingWithASection_DoesNotAllocate()
        {
            DebugHud hud = CreateHud();
            hud.Register(new CountingSection("Custom group"));
            hud.Visible = false; // Building the text allocates by design; recording must not.
            yield return null;
            hud.StartRecording();
            hud.Tick();

            Assert.That(() => hud.Tick(), Is.Not.AllocatingGCMemory());

            hud.StopRecording();
            _csvPath = hud.LastCsvPath;
        }

        private static IEnumerator WaitFrames()
        {
            for (int i = 0; i < FramesToWait; i++)
            {
                yield return null;
            }
        }

        private DebugHud CreateHud()
        {
            _hudObject = new GameObject("DebugHud");
            return _hudObject.AddComponent<DebugHud>();
        }

        private PanelRenderer CreateHudWithPanel(out DebugHud hud)
        {
            _hudObject = new GameObject("DebugHud");
            PanelRenderer panelRenderer = _hudObject.AddComponent<PanelRenderer>();
            panelRenderer.panelSettings = CreatePanelSettings();
            hud = _hudObject.AddComponent<DebugHud>();
            return panelRenderer;
        }

        private PanelSettings CreatePanelSettings()
        {
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            _panelSettings.themeStyleSheet = _theme;
            return _panelSettings;
        }

        private VisualElement GetPanelRoot(PanelRenderer panelRenderer)
        {
            // The root is only exposed through the reload callback, which is invoked at once when the panel is loaded.
            _panelRoot = null;
            PanelRenderer.VersionedUIReloadCallback capture = (_, root, _) => _panelRoot = root;
            panelRenderer.RegisterUIReloadCallback(capture);
            panelRenderer.UnregisterUIReloadCallback(capture);

            Assert.That(_panelRoot, Is.Not.Null);
            return _panelRoot;
        }

        private void AssertHudLabelShown(PanelRenderer panelRenderer)
        {
            Label label = GetPanelRoot(panelRenderer).Q<Label>();
            Assert.That(label, Is.Not.Null);
            Assert.That(label.text, Does.StartWith("DEBUG HUD"));
            Assert.That(label.text, Does.Contain("\n\nFrame\n"));
        }

        /// <summary>Checks the file and returns its lines: header, then one row per frame with every column.</summary>
        private string[] AssertCsvWritten(string path, int columnCount)
        {
            _csvPath = path;
            Assert.That(File.Exists(path), Is.True, path);

            string[] lines = File.ReadAllLines(path);
            Assert.That(lines[0].Split(',').Length, Is.EqualTo(columnCount), lines[0]);
            Assert.That(lines.Length - 1, Is.GreaterThanOrEqualTo(FramesToWait - 1), "recorded frames");
            for (int i = 1; i < lines.Length; i++)
            {
                Assert.That(lines[i].Split(',').Length, Is.EqualTo(columnCount), lines[i]);
            }

            return lines;
        }

        /// <summary>A section with one CSV column: the number of frames it was sampled.</summary>
        private sealed class CountingSection : HudSection
        {
            private readonly string _title;
            private int _column;

            public CountingSection(string title)
            {
                _title = title;
            }

            public int SampleCount { get; private set; }

            public int ActivatedCount { get; private set; }

            public int DeactivatedCount { get; private set; }

            public override void OnActivated()
            {
                ActivatedCount++;
            }

            public override void OnDeactivated()
            {
                DeactivatedCount++;
            }

            public override void AddCsvColumns(CsvColumns columns)
            {
                _column = columns.Add("customCount");
            }

            public override void Sample()
            {
                SampleCount++;
            }

            public override void WriteCsv(CsvRow row)
            {
                row.Set(_column, SampleCount);
            }

            public override void AppendText(HudTextWriter text)
            {
                text.BeginGroup(_title).BeginRow().AppendCount("samples ", SampleCount);
            }
        }
    }
}
