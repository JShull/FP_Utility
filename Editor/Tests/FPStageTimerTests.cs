// Copyright (c) 2026 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md COMMERCIAL-LICENSE.md, and NOTICE.md.

namespace FuzzPhyte.Utility.Editor.Tests
{
    using System;
    using FuzzPhyte.Utility.DebugTools;
    using NUnit.Framework;

    public sealed class FPStageTimerTests
    {
        [Test]
        public void SplitsCoverOneTimelineAndStopOnce()
        {
            var timer=new FPStageTimer();
            timer.Mark("Load");
            timer.Finish("Ready");
            double elapsed=timer.TotalMilliseconds;
            timer.Mark("Late");
            timer.Finish("Duplicate");
            Assert.IsTrue(timer.Finished);
            Assert.AreEqual(2,timer.Count);
            Assert.AreEqual("Ready",timer[1].Name);
            Assert.AreEqual(elapsed,timer.TotalMilliseconds);
            Assert.AreEqual(elapsed,timer[1].ElapsedMilliseconds);
            Assert.AreEqual(elapsed,timer[0].Milliseconds+timer[1].Milliseconds,1e-8);
            StringAssert.Contains("Load",timer.ToString());
        }

        [Test]
        public void CapacityIsBoundedAndIndependentPerTimer()
        {
            Assert.Throws<ArgumentOutOfRangeException>(()=>new FPStageTimer(0));
            var timer=new FPStageTimer(1);
            timer.Mark("First");
            timer.Finish("Overflow");
            Assert.IsTrue(timer.Truncated);
            Assert.AreEqual(1,timer.Count);
            Assert.AreEqual("First",timer[0].Name);
            Assert.GreaterOrEqual(timer.TotalMilliseconds,timer[0].ElapsedMilliseconds);
            Assert.Throws<ArgumentOutOfRangeException>(()=>{ _=timer[1]; });
            Assert.Zero(new FPStageTimer().Count);
        }
    }
}
