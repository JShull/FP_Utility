// Copyright (c) 2027 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md COMMERCIAL-LICENSE.md, and NOTICE.md.

namespace FuzzPhyte.Utility
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>UTC modification time and byte length of a regular file.</summary>
    public readonly struct FPFileMetadata
    {
        public readonly long LastWriteUtcTicks,Length;
        public readonly bool Native;

        private FPFileMetadata(long ticks,long length,bool native)
        {
            LastWriteUtcTicks=ticks;
            Length=length;
            Native=native;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int FPFileStat([MarshalAs(UnmanagedType.LPUTF8Str)] string path,
            out long seconds,out long size);
#endif

        /// <summary>Use a fresh FileInfo. Managed fallback preserves normal file access exceptions.</summary>
        public static FPFileMetadata Read(FileInfo file)
        {
            if(file==null) throw new ArgumentNullException(nameof(file));
#if UNITY_IOS && !UNITY_EDITOR
            try
            {
                if(FPFileStat(file.FullName,out long seconds,out long size)==1 &&
                    TryUnix(seconds,size,out var data)) return data;
            }
            catch(EntryPointNotFoundException) { }
            catch(DllNotFoundException) { }
#endif
            return new FPFileMetadata(file.LastWriteTimeUtc.Ticks,file.Length,false);
        }

        // Match Unity IL2CPP Posix/File.cpp TimeToTicks(st_mtime), including its whole-second precision.
        internal static bool TryUnix(long seconds,long size,out FPFileMetadata data)
        {
            data=default;
            if(size<0 || seconds < -62135596800L || seconds > 253402300799L) return false;
            data=new FPFileMetadata(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcTicks,size,true);
            return true;
        }
    }
}
