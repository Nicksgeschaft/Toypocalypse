using System;
using System.Text;
using Unity.Profiling;

namespace Toypocalypse.DevTools
{
    /// <summary>
    /// Reads profiler markers of the last frame (development builds only), so a slow frame can be attributed:
    /// scripts, rendering, waiting for the GPU, garbage collection. Unknown markers are skipped.
    /// </summary>
    public sealed class FrameProbe : IDisposable
    {
        private static readonly (ProfilerCategory Category, string Marker, string Label)[] Markers =
        {
            (ProfilerCategory.Internal, "Main Thread", "main"),
            (ProfilerCategory.Internal, "PlayerLoop", "loop"),
            (ProfilerCategory.Scripts, "Update.ScriptRunBehaviourUpdate", "update"),
            (ProfilerCategory.Scripts, "PreLateUpdate.ScriptRunBehaviourLateUpdate", "lateUpdate"),
            (ProfilerCategory.Render, "PostLateUpdate.FinishFrameRendering", "render"),
            (ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread", "waitPresent"),
            (ProfilerCategory.Render, "Gfx.WaitForRenderThread", "waitRenderThread"),
            (ProfilerCategory.Internal, "Semaphore.WaitForSignal", "waitSignal"),
            (ProfilerCategory.Scripts, "GC.Collect", "gcCollect"),
            (ProfilerCategory.Gui, "UIElementsUpdatePanel", "ui"),
            (ProfilerCategory.Internal, "PostLateUpdate.PlayerUpdateCanvases", "canvases"),
            (ProfilerCategory.Loading, "Shader.CreateGPUProgram", "shaderCompile"),
        };

        private readonly ProfilerRecorder[] recorders = new ProfilerRecorder[Markers.Length];
        private readonly ProfilerRecorder gcAllocated;
        private readonly StringBuilder text = new StringBuilder(256);
        private int lastGcCount;

        public FrameProbe()
        {
            for (int i = 0; i < Markers.Length; i++)
            {
                recorders[i] = ProfilerRecorder.StartNew(Markers[i].Category, Markers[i].Marker);
            }

            gcAllocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            lastGcCount = GC.CollectionCount(0);
        }

        /// <summary>Times in ms of the last finished frame; call it once per frame so the GC count stays current.</summary>
        public string Describe()
        {
            text.Clear();
            for (int i = 0; i < recorders.Length; i++)
            {
                if (recorders[i].Valid && recorders[i].LastValue > 0)
                {
                    text.Append(Markers[i].Label).Append(' ').Append((recorders[i].LastValue / 1e6).ToString("0.0")).Append(" ms, ");
                }
            }

            if (gcAllocated.Valid)
            {
                text.Append("gcAlloc ").Append(gcAllocated.LastValue / 1024).Append(" KB, ");
            }

            int gcCount = GC.CollectionCount(0);
            text.Append("gcRuns ").Append(gcCount - lastGcCount);
            return text.ToString();
        }

        /// <summary>Bytes allocated on the managed heap in the last frame (0 if unknown).</summary>
        public long LastAllocatedBytes => gcAllocated.Valid ? gcAllocated.LastValue : 0;

        public void Tick()
        {
            lastGcCount = GC.CollectionCount(0);
        }

        public void Dispose()
        {
            for (int i = 0; i < recorders.Length; i++)
            {
                recorders[i].Dispose();
            }

            gcAllocated.Dispose();
        }
    }
}
