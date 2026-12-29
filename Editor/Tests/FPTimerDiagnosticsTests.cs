// Copyright (c) 2026 John B. Shull. See LICENSE.md.

namespace FuzzPhyte.Utility.Editor.Tests
{
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;

    public sealed class FPTimerDiagnosticsTests
    {
        private sealed class TestTimer : FP_Timer
        {
            public void Tick() => Update();
        }

        [Test]
        public void CompletionAlwaysRunsCallbackAndOnlyLogsWhenEnabled()
        {
            var root = new GameObject("Timer diagnostics");
            try
            {
                root.SetActive(false);
                var timer = root.AddComponent<TestTimer>();
                int calls = 0;
                var handle = timer.StartTimer(0f, () => calls++);
                Assert.That(handle, Is.Not.Null);
#if FP_VERBOSE_DIAGNOSTICS
                LogAssert.Expect(LogType.Log, $"[FP_Timer] Timer finished for {handle.onFinish.Method.Name}.");
#endif
                timer.Tick();
                timer.Tick();
                Assert.That(calls, Is.EqualTo(1));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
