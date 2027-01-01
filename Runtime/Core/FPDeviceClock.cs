// Copyright (c) 2027 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md COMMERCIAL-LICENSE.md, and NOTICE.md.

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("com.fuzzphyte.utility.editor.tests")]

namespace FuzzPhyte.Utility
{
    using System;
    using System.Runtime.InteropServices;
    using UnityEngine;

    /// <summary>Main-thread device time. Cache the offset only, never the current instant.</summary>
    public static class FPDeviceClock
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int FPDeviceClockOffsetSeconds(long unixMilliseconds);
        private static readonly OffsetCache Cache=new OffsetCache("iOS",FPDeviceClockOffsetSeconds);
#elif UNITY_ANDROID && !UNITY_EDITOR
        private static int AndroidOffset(long unixMilliseconds)
        {
            using var type=new AndroidJavaClass("java.util.TimeZone");
            using var zone=type.CallStatic<AndroidJavaObject>("getDefault");
            int milliseconds=zone.Call<int>("getOffset",unixMilliseconds);
            return milliseconds%1000==0 ? milliseconds/1000 : int.MinValue;
        }
        private static readonly OffsetCache Cache=new OffsetCache("Android",AndroidOffset);
#else
        private static readonly OffsetCache Cache=new OffsetCache("Managed",null);
#endif
        public static DateTimeOffset Now=>Cache.Read(DateTimeOffset.UtcNow);
        public static DateTime Today=>Now.Date;
        /// <summary>Provider used for the last read, including any fallback.</summary>
        public static string Source=>Cache.Source;

        /// <summary>Call on resume or a timezone change. Managed zone data is refreshed on demand.</summary>
        public static void Invalidate()=>Cache.Invalidate();

        internal sealed class OffsetCache
        {
            private readonly string provider;
            private readonly Func<long,int> secondsAt;
            private long minute=-1;
            private TimeSpan offset;
            private bool refreshManaged;
            internal string Source { get; private set; }="Unread";

            internal OffsetCache(string provider,Func<long,int> secondsAt)
            {
                this.provider=provider;
                this.secondsAt=secondsAt;
            }

            internal void Invalidate()
            {
                minute=-1;
                refreshManaged=true;
            }

            internal DateTimeOffset Read(DateTimeOffset instant)
            {
                long key=instant.UtcTicks/TimeSpan.TicksPerMinute;
                if(key!=minute)
                {
                    if(TryNative(instant,out offset)) Source=provider;
                    else
                    {
                        if(refreshManaged) TimeZoneInfo.ClearCachedData();
                        refreshManaged=false;
                        offset=TimeZoneInfo.Local.GetUtcOffset(instant);
                        Source=secondsAt==null?"Managed":"Managed fallback";
                    }
                    minute=key;
                }
                return instant.ToOffset(offset);
            }

            private bool TryNative(DateTimeOffset instant,out TimeSpan result)
            {
                result=default;
                if(secondsAt==null) return false;
                try
                {
                    int seconds=secondsAt(instant.ToUnixTimeMilliseconds());
                    if(seconds < -50400 || seconds > 50400 || seconds%60!=0) return false;
                    result=TimeSpan.FromSeconds(seconds);
                    return true;
                }
                catch(DllNotFoundException) { return false; }
                catch(EntryPointNotFoundException) { return false; }
#if UNITY_ANDROID && !UNITY_EDITOR
                catch(AndroidJavaException) { return false; }
                catch(MissingMethodException) { return false; }
#endif
            }
        }
    }
}
