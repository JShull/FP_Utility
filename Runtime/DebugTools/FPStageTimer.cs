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
    using System;
    using System.Diagnostics;
    using System.Globalization;
    using System.Text;

    /// <summary>Single-threaded, bounded wall-clock splits. Pass constant labels to avoid per-mark allocations.</summary>
    public sealed class FPStageTimer
    {
        public readonly struct Stage
        {
            public readonly string Name;
            public readonly double Milliseconds;
            public readonly double ElapsedMilliseconds;

            internal Stage(string name,long ticks,long elapsed)
            {
                Name=name;
                Milliseconds=ticks*1000d/Stopwatch.Frequency;
                ElapsedMilliseconds=elapsed*1000d/Stopwatch.Frequency;
            }
        }

        private readonly Stage[] stages;
        private readonly long start;
        private long previous;
        public int Count { get; private set; }
        public bool Finished { get; private set; }
        public bool Truncated { get; private set; }
        public double TotalMilliseconds=>(previous-start)*1000d/Stopwatch.Frequency;
        public Stage this[int index]=>index>=0 && index<Count ? stages[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public FPStageTimer(int capacity=32)
        {
            if(capacity<1) throw new ArgumentOutOfRangeException(nameof(capacity));
            stages=new Stage[capacity];
            start=previous=Stopwatch.GetTimestamp();
        }

        /// <summary>Close the interval since construction or the last mark. Extra intervals still count toward the total.</summary>
        public void Mark(string name)
        {
            if(Finished) return;
            long now=Stopwatch.GetTimestamp();
            if(Count<stages.Length) stages[Count++]=new Stage(name,now-previous,now-start);
            else Truncated=true;
            previous=now;
        }

        public void Finish(string name)
        {
            Mark(name);
            Finished=true;
        }

        /// <summary>Format only after measurement. Send the result to any log sink.</summary>
        public override string ToString()
        {
            var text=new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture,"Total {0:F2} ms",TotalMilliseconds);
            for(int i=0;i<Count;i++)
                text.AppendFormat(CultureInfo.InvariantCulture,"\n{0} {1:F2} ms (+{2:F2} ms elapsed)",
                    stages[i].Name,stages[i].Milliseconds,stages[i].ElapsedMilliseconds);
            if(Truncated) text.Append("\nAdditional stages omitted");
            return text.ToString();
        }
    }
}
