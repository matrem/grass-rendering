using UnityEngine;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Time targets of one quality level, shown in red in the <see cref="DebugHud"/> when a value is over them.
    /// One asset per class of hardware (for example per GPU); the HUD takes one per Unity quality level and picks the
    /// asset of the current level when it builds its text. A limit of 0 means "no limit": the value is never red.
    /// Not sealed: a project can derive from it to add the targets of its own <see cref="HudSection"/>s, which read
    /// them from <see cref="HudTextWriter.Targets"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "GaiaGames/Diagnostics Targets", fileName = "DiagnosticsTargets")]
    public class DiagnosticsTargets : ScriptableObject
    {
        [Header("Frame")]
        [SerializeField, Min(0f), Tooltip("Whole-frame time target, in milliseconds (16.7 = 60 FPS). Compared with the average, 99th percentile and worst frame time, and the CPU and GPU frame times. 0: no limit.")]
        private float _frameTimeTargetMs = 16.7f;

        [Header("URP passes (GPU time, whole passes), 0 = no limit")]
        [SerializeField, Min(0f), Tooltip("Everything URP renders for the camera, in milliseconds.")]
        private float _cameraGpuLimitMs;

        [SerializeField, Min(0f), Tooltip("Main light shadow maps, in milliseconds.")]
        private float _shadowsGpuLimitMs;

        [SerializeField, Min(0f), Tooltip("SSAO, in milliseconds.")]
        private float _ssaoGpuLimitMs;

        [SerializeField, Min(0f), Tooltip("Depth (DepthNormals) prepass, in milliseconds. Measured in the Editor only.")]
        private float _depthGpuLimitMs;

        [SerializeField, Min(0f), Tooltip("Opaque colour pass, in milliseconds. Measured in the Editor only.")]
        private float _colourGpuLimitMs;

        [SerializeField, Min(0f), Tooltip("Motion vectors pass, in milliseconds. Measured in the Editor only.")]
        private float _motionVectorsGpuLimitMs;

        /// <summary>Whole-frame time target, in milliseconds (16.7 = 60 FPS); 0 = no target.</summary>
        public float FrameTimeTargetMs => _frameTimeTargetMs;

        /// <summary>GPU limit of everything URP renders for the camera, in milliseconds; 0 = no limit.</summary>
        public float CameraGpuLimitMs => _cameraGpuLimitMs;

        /// <summary>GPU limit of the main light shadow maps, in milliseconds; 0 = no limit.</summary>
        public float ShadowsGpuLimitMs => _shadowsGpuLimitMs;

        /// <summary>GPU limit of SSAO, in milliseconds; 0 = no limit.</summary>
        public float SsaoGpuLimitMs => _ssaoGpuLimitMs;

        /// <summary>
        /// GPU limit of the depth (DepthNormals) prepass, in milliseconds; 0 = no limit. Measured in the Editor only.
        /// </summary>
        public float DepthGpuLimitMs => _depthGpuLimitMs;

        /// <summary>
        /// GPU limit of the opaque colour pass, in milliseconds; 0 = no limit. Measured in the Editor only.
        /// </summary>
        public float ColourGpuLimitMs => _colourGpuLimitMs;

        /// <summary>
        /// GPU limit of the motion vectors pass, in milliseconds; 0 = no limit. Measured in the Editor only.
        /// </summary>
        public float MotionVectorsGpuLimitMs => _motionVectorsGpuLimitMs;

        /// <summary>
        /// Picks the targets of a Unity quality level; levels past the end of the list use the last asset.
        /// Null when the list is empty: nothing is shown in red.
        /// </summary>
        public static DiagnosticsTargets ForQualityLevel(DiagnosticsTargets[] targetsPerQualityLevel, int qualityLevel)
        {
            if (targetsPerQualityLevel == null || targetsPerQualityLevel.Length == 0)
            {
                return null;
            }

            int index = Mathf.Clamp(qualityLevel, 0, targetsPerQualityLevel.Length - 1);
            return targetsPerQualityLevel[index];
        }
    }
}
