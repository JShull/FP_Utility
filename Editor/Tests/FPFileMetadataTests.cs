// Copyright (c) 2027 John B. Shull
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
    using System.IO;
    using NUnit.Framework;

    public class FPFileMetadataTests
    {
        [TestCase(-1L)]
        [TestCase(0L)]
        [TestCase(1800000000L)]
        public void UnixSecondsMatchUtcFileTicks(long seconds)
        {
            Assert.IsTrue(FPFileMetadata.TryUnix(seconds,5000000000L,out var data));
            Assert.AreEqual(new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(seconds).Ticks,data.LastWriteUtcTicks);
            Assert.AreEqual(5000000000L,data.Length);
            Assert.IsTrue(data.Native);
        }

        [Test]
        public void InvalidMetadataCannotBecomeAStamp()
        {
            Assert.IsFalse(FPFileMetadata.TryUnix(long.MaxValue,0,out _));
            Assert.IsFalse(FPFileMetadata.TryUnix(long.MinValue,0,out _));
            Assert.IsFalse(FPFileMetadata.TryUnix(0,-1,out _));
        }

        [Test]
        public void EditorMatchesFileInfoAndPreservesMissingFileError()
        {
            string path=Path.GetTempFileName();
            try
            {
                File.WriteAllText(path,"abc");
                var data=FPFileMetadata.Read(new FileInfo(path));
                Assert.IsFalse(data.Native);
                Assert.AreEqual(3,data.Length);
                Assert.AreEqual(File.GetLastWriteTimeUtc(path).Ticks,data.LastWriteUtcTicks);
            }
            finally { File.Delete(path); }
            Assert.Throws<FileNotFoundException>(()=>FPFileMetadata.Read(new FileInfo(path)));
        }
    }
}
