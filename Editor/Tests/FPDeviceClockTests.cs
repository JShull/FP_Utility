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
    using NUnit.Framework;

    public sealed class FPDeviceClockTests
    {
        [TestCase(345,2027,1,1,1,45)]
        [TestCase(-210,2026,12,31,16,30)]
        [TestCase(840,2027,1,1,10,0)]
        public void LocalCalendarPreservesInstant(int minutes,int year,int month,int day,int hour,int minute)
        {
            var utc=new DateTimeOffset(2026,12,31,20,0,0,TimeSpan.Zero);
            var clock=new FPDeviceClock.OffsetCache("Test",ms=>minutes*60);
            var local=clock.Read(utc);
            Assert.AreEqual(utc,local);
            Assert.AreEqual(new DateTime(year,month,day,hour,minute,0),local.DateTime);
            Assert.AreEqual("Test",clock.Source);
        }

        [TestCase(3,14,7,-5,-4,3)]
        [TestCase(11,7,6,-4,-5,1)]
        public void OffsetChangesAcrossDaylightSavingBoundary(int month,int day,int hour,int before,int after,int localHour)
        {
            var boundary=new DateTimeOffset(2027,month,day,hour,0,0,TimeSpan.Zero);
            var clock=new FPDeviceClock.OffsetCache("Test",ms=>(ms<boundary.ToUnixTimeMilliseconds()?before:after)*3600);
            Assert.AreEqual(TimeSpan.FromHours(before),clock.Read(boundary.AddSeconds(-1)).Offset);
            Assert.AreEqual(localHour,clock.Read(boundary).Hour);
            Assert.AreEqual(TimeSpan.FromHours(after),clock.Read(boundary).Offset);
            Assert.AreEqual(TimeSpan.FromHours(before),clock.Read(boundary.AddSeconds(-1)).Offset);
        }

        [Test]
        public void CacheKeepsTimeMovingAndRefreshesOnResume()
        {
            int calls=0;
            var clock=new FPDeviceClock.OffsetCache("Test",ms=>++calls==1?0:3600);
            var now=new DateTimeOffset(2027,1,1,12,0,0,TimeSpan.Zero);
            var first=clock.Read(now);
            Assert.AreEqual(first.AddSeconds(45),clock.Read(now.AddSeconds(45)));
            Assert.AreEqual(1,calls);
            clock.Invalidate();
            Assert.AreEqual(13,clock.Read(now.AddSeconds(46)).Hour);
            Assert.AreEqual(2,calls);
        }

        [TestCase(int.MinValue)]
        [TestCase(50460)]
        [TestCase(1)]
        public void InvalidNativeOffsetsUseManagedTime(int seconds)
        {
            var clock=new FPDeviceClock.OffsetCache("Test",ms=>seconds);
            var now=DateTimeOffset.UtcNow;
            Assert.AreEqual(TimeZoneInfo.Local.GetUtcOffset(now),clock.Read(now).Offset);
            Assert.AreEqual("Managed fallback",clock.Source);
        }

        [Test]
        public void MissingPluginFallsBack()
        {
            var clock=new FPDeviceClock.OffsetCache("Test",ms=>throw new EntryPointNotFoundException());
            var utc=DateTimeOffset.UtcNow;
            Assert.AreEqual(utc,clock.Read(utc));
            Assert.AreEqual("Managed fallback",clock.Source);
        }
    }
}
