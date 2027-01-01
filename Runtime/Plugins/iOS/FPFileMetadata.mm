// Copyright (c) 2027 John B. Shull
// FuzzPhyte LLC is a company associated with John B. Shull
// This file is part of FP_Utility Package.
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md COMMERCIAL-LICENSE.md, and NOTICE.md.

#include <sys/stat.h>
#include <stdint.h>

extern "C" int32_t FPFileStat(const char *path, int64_t *seconds, int64_t *size)
{
    struct stat info;
    if (!path || !seconds || !size || stat(path, &info) != 0 || !S_ISREG(info.st_mode))
        return 0;
    *seconds = info.st_mtimespec.tv_sec;
    *size = info.st_size;
    return 1;
}
