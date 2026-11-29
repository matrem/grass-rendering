using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// GPU time of URP's passes, read from URP's own profiler markers: a <see cref="ProfilingSampler"/> created with
    /// the same name shares the marker. Times are whole-pass totals (everything drawn in the pass). Measured with
    /// <see cref="GpuMarkerProbe"/> (URP 17.6): in players only the scopes URP records itself have a GPU time (camera,
    /// main light shadows, SSAO); the Render Graph pass markers (depth, colour, motion vectors) have one in the Editor
    /// only, whatever the graphics threading mode. Editor and development players only (profiler markers); NaN when
    /// not measured.
    /// Create one when you start measuring, call <see cref="Fill"/> once per frame, dispose it when you stop. Several
    /// instances can live at once (the HUD's "URP passes" group and a benchmark, for example): they share one set of
    /// samplers, recording from the first instance created until the last one is disposed. A GPU time is reported a
    /// few frames after the GPU ran the pass (UnityConcepts: Profiling markers).
    /// </summary>
    public sealed class UrpPassTimings : IDisposable
    {
        /// <summary>URP marker of everything rendered for the camera; measured in players and in the Editor.</summary>
        public const string CameraMarker = "ExecuteRenderGraph";

        /// <summary>URP marker of the main light shadow maps; measured in players and in the Editor.</summary>
        public const string ShadowsMarker = "MainLightShadow";

        /// <summary>URP marker of SSAO; measured in players and in the Editor.</summary>
        public const string SsaoMarker = "SSAO";

        /// <summary>Render Graph marker of the depth (DepthNormals) prepass; measured in the Editor only.</summary>
        public const string DepthMarker = "DrawDepthNormalPrepass";

        /// <summary>Render Graph marker of the opaque colour pass; measured in the Editor only.</summary>
        public const string ColourMarker = "DrawOpaqueObjects";

        /// <summary>Render Graph marker of the motion vectors pass; measured in the Editor only.</summary>
        public const string MotionVectorsMarker = "DrawMotionVectors";

        // Shared by every instance: one sampler per marker, so that disposing one instance cannot stop the recording
        // another one still reads. Created by the first instance, disposed with the last.
        private static ProfilingSampler s_Camera;
        private static ProfilingSampler s_Shadows;
        private static ProfilingSampler s_Ssao;
        private static ProfilingSampler s_Depth;
        private static ProfilingSampler s_Colour;
        private static ProfilingSampler s_MotionVectors;
        private static int s_InstanceCount;

        private bool _disposed;

        /// <summary>
        /// Starts measuring: the first instance creates the shared samplers and turns their recording on (GPU timestamp
        /// queries around URP's passes). Allocates: create it when you start measuring, not every frame.
        /// </summary>
        public UrpPassTimings()
        {
            if (s_InstanceCount++ > 0)
            {
                return;
            }

            s_Camera = new ProfilingSampler(CameraMarker);
            s_Shadows = new ProfilingSampler(ShadowsMarker);
            s_Ssao = new ProfilingSampler(SsaoMarker);
            s_Depth = new ProfilingSampler(DepthMarker);
            s_Colour = new ProfilingSampler(ColourMarker);
            s_MotionVectors = new ProfilingSampler(MotionVectorsMarker);

            // Recording on: Unity keeps the CPU and GPU times of the marker so that gpuElapsedTime can return them.
            SetRecording(true);
        }

        /// <summary>Instances alive. Tests only.</summary>
        internal static int InstanceCount => s_InstanceCount;

        /// <summary>Writes the GPU time of every pass into <paramref name="times"/>. Does not allocate.</summary>
        public void Fill(ref UrpPassTimes times)
        {
            Debug.Assert(!_disposed, "UrpPassTimings used after Dispose.");
            times.CameraGpuMs = Read(s_Camera);
            times.ShadowsGpuMs = Read(s_Shadows);
            times.SsaoGpuMs = Read(s_Ssao);
            times.DepthGpuMs = Read(s_Depth);
            times.ColourGpuMs = Read(s_Colour);
            times.MotionVectorsGpuMs = Read(s_MotionVectors);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (--s_InstanceCount > 0)
            {
                return;
            }

            // Also covers an instance created before a statics reset (ResetStatics) and disposed after it.
            s_InstanceCount = 0;
            if (s_Camera == null)
            {
                return;
            }

            SetRecording(false);
            DisposeSamplers();
        }

        // Enter Play Mode without domain reload keeps static fields: start every play session without instances.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (s_Camera != null)
            {
                SetRecording(false);
                DisposeSamplers();
            }

            s_InstanceCount = 0;
        }

        private static void SetRecording(bool enabled)
        {
            s_Camera.enableRecording = enabled;
            s_Shadows.enableRecording = enabled;
            s_Ssao.enableRecording = enabled;
            s_Depth.enableRecording = enabled;
            s_Colour.enableRecording = enabled;
            s_MotionVectors.enableRecording = enabled;
        }

        private static void DisposeSamplers()
        {
            s_Camera.Dispose();
            s_Shadows.Dispose();
            s_Ssao.Dispose();
            s_Depth.Dispose();
            s_Colour.Dispose();
            s_MotionVectors.Dispose();
            s_Camera = null;
            s_Shadows = null;
            s_Ssao = null;
            s_Depth = null;
            s_Colour = null;
            s_MotionVectors = null;
        }

        private static float Read(ProfilingSampler sampler)
        {
            // Not ProfilingSampler.gpuSampleCount: it throws while the recorder has no sample (Core RP 17.6).
            // A pass that ran always takes some GPU time: 0 means not measured.
            return GpuTime.MeasuredOrNaN(sampler.gpuElapsedTime);
        }
    }
}
