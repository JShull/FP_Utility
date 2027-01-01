// Copyright (c) 2026 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md COMMERCIAL-LICENSE.md, and NOTICE.md.

namespace FuzzPhyte.Utility.DebugTools
{
    using UnityEngine;
    using Unity.Profiling;
    public static class FPMemoryDebug
    {
#if UNITY_EDITOR
        private static ProfilerRecorder _totalUsed;
        private static ProfilerRecorder _totalReserved;
        private static ProfilerRecorder _gcUsed;
        private static ProfilerRecorder _gfxUsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            _totalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _totalReserved = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
            _gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _gfxUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public static void Log(string label)
        {
            Debug.Log(
             $"[FP_MEM] {label} | " +
             $"Used={ReadRecorder(_totalUsed)} | " +
             $"Reserved={ReadRecorder(_totalReserved)} | " +
             $"GC={ReadRecorder(_gcUsed)} | " +
             $"Gfx={ReadRecorder(_gfxUsed)} | " +
             $"Textures={Resources.FindObjectsOfTypeAll<Texture2D>().Length} | " +
             $"Audio={Resources.FindObjectsOfTypeAll<AudioClip>().Length} | " +
             $"Meshes={Resources.FindObjectsOfTypeAll<Mesh>().Length} | " +
             $"Materials={Resources.FindObjectsOfTypeAll<Material>().Length} | " +
             $"RenderTextures={Resources.FindObjectsOfTypeAll<RenderTexture>().Length} | " +
             $"ScriptableObjects={Resources.FindObjectsOfTypeAll<ScriptableObject>().Length}"
         );
        }
        private static string ReadRecorder(ProfilerRecorder recorder)
        {
            if (!recorder.Valid)
            {
                return "INVALID";
            }

            return $"{recorder.LastValue / (1024f * 1024f):F1}MB";
        }
#else
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public static void Log(string label) { }
#endif
    }
}
