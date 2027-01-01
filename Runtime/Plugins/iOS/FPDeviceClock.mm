// Copyright (c) 2027 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md COMMERCIAL-LICENSE.md, and NOTICE.md.

#import <Foundation/Foundation.h>
#include <stdint.h>

// Ask for the offset at the same UTC instant sampled by the caller.
extern "C" int32_t FPDeviceClockOffsetSeconds(int64_t unixMilliseconds)
{
    @autoreleasepool
    {
        NSTimeZone *zone = [NSTimeZone localTimeZone];
        NSDate *instant = [NSDate dateWithTimeIntervalSince1970:unixMilliseconds / 1000.0];
        if (!zone || !instant) return INT32_MIN;
        return (int32_t)[zone secondsFromGMTForDate:instant];
    }
}
