using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
#if DIAGNOSTICS_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// On-screen debug HUD: frame times, GC allocation and URP pass GPU times, with the values over the targets of the
    /// current quality level in red, and CSV recording of the same values (one row per frame).
    /// Add it with GameObject > GaiaGames > Debug HUD; F1 shows or hides it, F2 starts or stops CSV recording.
    /// Other systems add their own values with a <see cref="HudSection"/>, registered with <see cref="Register"/>.
    /// Sampling and recording never allocate; the text is rebuilt at a low rate, only while visible. The label is drawn
    /// by the <see cref="PanelRenderer"/> of the same GameObject.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class DebugHud : MonoBehaviour
    {
        private const string CsvFolderName = "DiagnosticsLogs";
        private const float HudFontSize = 13f;
        private const float HudMarginPixels = 8f;
        private const float HudPaddingPixels = 6f;

        [SerializeField, Tooltip("First word of the header line.")]
        private string _title = "DEBUG HUD";

        [SerializeField, Tooltip("Targets per Unity quality level (index = level), shown in red when exceeded. Levels past the end use the last asset. Empty: nothing is red except GC allocations.")]
        private DiagnosticsTargets[] _targetsPerQualityLevel = Array.Empty<DiagnosticsTargets>();

        [SerializeField, Tooltip("Show and record the GPU time of URP's passes (camera, shadows, SSAO; depth, colour and motion vectors in the Editor).")]
        private bool _urpPassTimings = true;

        [SerializeField, Min(30), Tooltip("Frames kept for the average, 99th percentile and worst frame (frames).")]
        private int _historyFrames = 300;

        [SerializeField, Range(1f, 30f), Tooltip("HUD text refresh rate, in hertz.")]
        private float _refreshRateHz = 4f;

        [SerializeField, Tooltip("Show the HUD when the component is enabled.")]
        private bool _visibleOnStart = true;

        [SerializeField, Min(60), Tooltip("CSV recording capacity, in frames (36000 = 10 minutes at 60 FPS).")]
        private int _csvCapacityFrames = 36000;

#if DIAGNOSTICS_INPUT_SYSTEM
        [SerializeField, Tooltip("Key that shows or hides the HUD.")]
        private Key _toggleKey = Key.F1;

        [SerializeField, Tooltip("Key that starts or stops CSV recording.")]
        private Key _recordKey = Key.F2;
#elif ENABLE_LEGACY_INPUT_MANAGER
        [SerializeField, Tooltip("Key that shows or hides the HUD.")]
        private KeyCode _toggleKey = KeyCode.F1;

        [SerializeField, Tooltip("Key that starts or stops CSV recording.")]
        private KeyCode _recordKey = KeyCode.F2;
#endif

        // Sections registered by other systems: kept while the HUD is disabled, so a system can register at any time.
        private readonly List<HudSection> _registeredSections = new List<HudSection>();

        // Built-in sections (Frame, URP passes) then the registered ones, in that order: what Update samples and shows.
        private readonly List<HudSection> _sections = new List<HudSection>();

        // The sections of the current recording, with columns in the CSV layout. A section registered during a
        // recording is not in it: its column indices are given only when the next recording starts.
        private readonly List<HudSection> _csvSections = new List<HudSection>();
        private readonly CsvColumns _csvColumns = new CsvColumns();

        private PanelRenderer _panelRenderer;
        private PanelRenderer.VersionedUIReloadCallback _onUIReload;
        private Label _label;
        private FrameStatsSampler _sampler;
        private FrameSection _frameSection;
        private UrpPassSection _urpPassSection;
        private HudText _text;
        private CsvLogger _csvLogger;
        private string[] _qualityNames;
        private string _header;
        private bool _visible;
        private bool _recording;
        private float _nextRefreshTime;

        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                _nextRefreshTime = 0f;
                if (_label != null)
                {
                    _label.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
        }

        public bool IsRecording => _recording;

        /// <summary>Path of the last CSV written by <see cref="StopRecording"/>, or null.</summary>
        public string LastCsvPath { get; private set; }

        /// <summary>Whole-frame values; null while the component is disabled.</summary>
        internal FrameStatsSampler Sampler => _sampler;

        /// <summary>
        /// Adds a section, shown and recorded after the HUD's own groups and the sections registered before it. Call
        /// once, when the system that owns the section starts; registering twice does nothing. A section registered
        /// during a recording joins the next recording. Works while the HUD is disabled.
        /// </summary>
        public void Register(HudSection section)
        {
            if (section == null || _registeredSections.Contains(section))
            {
                return;
            }

            _registeredSections.Add(section);
            RebuildSectionList();
        }

        /// <summary>Removes a section; its CSV columns stay empty until the end of the current recording.</summary>
        public void Unregister(HudSection section)
        {
            if (_registeredSections.Remove(section))
            {
                _csvSections.Remove(section);
                RebuildSectionList();
            }
        }

        /// <summary>
        /// Starts a CSV recording: lays out the columns of every section and clears the rows. Allocates (the row buffer
        /// the first time, the column names): call at the start of a run, not every frame.
        /// </summary>
        public void StartRecording()
        {
            if (_sampler == null)
            {
                return;
            }

            _csvColumns.Clear();
            _csvSections.Clear();
            for (int i = 0; i < _sections.Count; i++)
            {
                _sections[i].AddCsvColumns(_csvColumns);
                _csvSections.Add(_sections[i]);
            }

            string[] names = _csvColumns.ToArray();
            if (_csvLogger == null)
            {
                _csvLogger = new CsvLogger(names, _csvCapacityFrames);
            }
            else
            {
                _csvLogger.SetColumns(names);
            }

            _recording = true;
        }

        /// <summary>Stops recording and writes the CSV under persistentDataPath. Allocates (end of a run).</summary>
        public void StopRecording()
        {
            if (!_recording)
            {
                return;
            }

            _recording = false;
            string fileName = "frames_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv";
            LastCsvPath = Path.Combine(Application.persistentDataPath, CsvFolderName, fileName);
            _csvLogger.WriteToFile(LastCsvPath);
            Debug.Log($"Diagnostics CSV written: {LastCsvPath} ({_csvLogger.RowCount} frames, {_csvLogger.DroppedRows} dropped)");
        }

        private void OnEnable()
        {
            _sampler = new FrameStatsSampler(_historyFrames);
            _frameSection = new FrameSection(_sampler);
            _urpPassSection = _urpPassTimings ? new UrpPassSection() : null;
            RebuildSectionList();
            _text = new HudText();
            _qualityNames = QualitySettings.names;
            _header = BuildHeader();
            _visible = _visibleOnStart;
            _nextRefreshTime = 0f;
            _label ??= CreateLabel();
            _label.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;

            // PanelRenderer does not expose its root element: the callback receives it. Invoked at once if the panel is
            // already loaded, then on every UI reload (UnityConcepts: Panel Renderer).
            _panelRenderer = GetComponent<PanelRenderer>();
            _onUIReload ??= OnUIReload;
            _panelRenderer.RegisterUIReloadCallback(_onUIReload);
        }

        private void OnDisable()
        {
            StopRecording();
            if (_panelRenderer != null)
            {
                _panelRenderer.UnregisterUIReloadCallback(_onUIReload);
            }

            _label.RemoveFromHierarchy();
            _urpPassSection?.Dispose();
            _urpPassSection = null;
            _frameSection = null;
            _sampler?.Dispose();
            _sampler = null;
            _csvSections.Clear();
            RebuildSectionList();
        }

        private void Update()
        {
            Tick();
        }

        /// <summary>
        /// One frame of the HUD, called from <c>Update</c> (and by the tests). Steps:
        /// 1. keys: F1 shows or hides the HUD, F2 starts or stops recording (writes the CSV on stop);
        /// 2. sample the whole-frame values (FrameStatsSampler);
        /// 3. let every section sample what it measures itself (URP passes);
        /// 4. while recording, add one CSV row: every section of the recording sets its cells;
        /// 5. while visible, at the refresh rate (`_refreshRateHz`), rebuild the text. The only step that allocates.
        /// Sections whose owner sets their values in its own Update or LateUpdate give this frame's or the previous
        /// frame's values, depending on the script order: fine for values that are already a few frames late.
        /// </summary>
        internal void Tick()
        {
            // 1. Keys.
            HandleKeys();

            // 2. Whole-frame values.
            _sampler.Sample();

            // 3. Sections.
            for (int i = 0; i < _sections.Count; i++)
            {
                _sections[i].Sample();
            }

            // 4. CSV row.
            if (_recording)
            {
                _csvLogger.BeginRow();
                var row = new CsvRow(_csvLogger);
                for (int i = 0; i < _csvSections.Count; i++)
                {
                    _csvSections[i].WriteCsv(row);
                }

                _csvLogger.EndRow();
            }

            // 5. HUD text.
            if (_visible && Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + 1f / _refreshRateHz;
                RefreshText();
            }
        }

        private void RebuildSectionList()
        {
            _sections.Clear();
            if (_frameSection != null)
            {
                _sections.Add(_frameSection);
            }

            if (_urpPassSection != null)
            {
                _sections.Add(_urpPassSection);
            }

            _sections.AddRange(_registeredSections);
        }

        private void RefreshText()
        {
            if (_label.panel == null)
            {
                return;
            }

            int level = QualitySettings.GetQualityLevel();
            string levelName = level >= 0 && level < _qualityNames.Length ? _qualityNames[level] : "?";
            DiagnosticsTargets targets = DiagnosticsTargets.ForQualityLevel(_targetsPerQualityLevel, level);
            _label.text = _text.Build(_header, levelName, targets, _sections, _recording ? _csvLogger : null);
        }

        private void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
        {
            // A reload can rebuild or clear the root: attach the label again when it is no longer a child.
            if (_label.parent == root)
            {
                return;
            }

            root.Add(_label);
            _nextRefreshTime = 0f;
        }

        private static Label CreateLabel()
        {
            var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = true };
            IStyle style = label.style;
            style.position = Position.Absolute;
            style.left = HudMarginPixels;
            style.top = HudMarginPixels;
            style.paddingLeft = HudPaddingPixels;
            style.paddingRight = HudPaddingPixels;
            style.paddingTop = HudPaddingPixels;
            style.paddingBottom = HudPaddingPixels;
            style.backgroundColor = new Color(0f, 0f, 0f, 0.65f);
            style.color = Color.white;
            style.fontSize = HudFontSize;
            style.whiteSpace = WhiteSpace.Pre;
            return label;
        }

        private string BuildHeader()
        {
#if DIAGNOSTICS_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            return _title + "  [" + _toggleKey + "] hide  [" + _recordKey + "] record CSV";
#else
            return _title;
#endif
        }

        private void HandleKeys()
        {
#if DIAGNOSTICS_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            bool togglePressed = keyboard[_toggleKey].wasPressedThisFrame;
            bool recordPressed = keyboard[_recordKey].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool togglePressed = Input.GetKeyDown(_toggleKey);
            bool recordPressed = Input.GetKeyDown(_recordKey);
#else
            bool togglePressed = false;
            bool recordPressed = false;
#endif
            if (togglePressed)
            {
                Visible = !_visible;
            }

            if (recordPressed)
            {
                if (_recording)
                {
                    StopRecording();
                }
                else
                {
                    StartRecording();
                }
            }
        }
    }
}
