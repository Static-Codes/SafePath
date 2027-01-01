// Copyright (c) 2026 Static Codes (git@staticcodes.dev)
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.


namespace SafePath;

/// <summary> Maps a native error code onto the exception the BCL throws for the same failure. </summary>
/// <remarks>
/// Used by the members that answer with a <c>bool</c> or an enum, which have no other way to report a failure. <br/>
/// Validate and ValidatePathHandle report through <see cref="FailureReasons"/> instead.
/// </remarks>
internal static class NativeError
{   

    /// <summary> Returned in place of an errno when libc does not export the stat function that SafePath needs. </summary>
    internal const int StatUnavailable = -2;
    private static bool IsBsd => OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD();

    # region Unix-like / Linux Error constants

    /// <summary> ErrnoNoEntry. (Errno: 2 on all platforms) </summary>
    internal const int ENOENT = 0x02;

    /// <summary> ErrnoNotDirectory (Errno: 20 on all platforms). </summary>
    internal const int ENOTDIR = 0x14;

    /// <summary> Too many links. (Errno: 31 on all platforms)</summary>
    /// <remarks> 
    /// Only used on FreeBSD hosts when <see cref="Library.O_NOFOLLOW"/> is specified and the target path is a symlink. 
    /// </remarks> 
    internal static int EMLINK => 31;

    /// <summary> File name too long. </summary>
    /// <remarks>
    /// <list type="bullet">
    ///    <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/errno.h#L183</item>
    ///    <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/errno.h#n128</item>
    ///    <item><b>Linux (glibc) [X64/ARM64]</b>: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/errno.h#L8 </item>
    ///    <item><b>Linux (musl) [X64/ARM64]</b>: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/errno.h#L36 </item>
    /// </list>
    /// </remarks>
    /// <summary> File name too long. (Errno: 36 on Linux, 63 on macOS and FreeBSD) </summary>
    internal static int ENAMETOOLONG => IsBsd ? 63 : 36;
    
    /// <summary> Invalid argument. (Errno: 22) </summary>
    /// <remarks>References: <br/>
    /// <list type="bullet">
    ///    <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/2ff845c2e033bd0ff64b5b6aa6063a1f8f65aa32/bsd/sys/errno.h#L114</item>
    ///    <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/errno.h#n72</item>
    /// <b>Linux (glibc)</b>:
    /// <list type="bullet">
    ///     <item>X64: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/__O_PATH</item>
    ///     <item>ARM64: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/fcntl.h#L88</item>
    /// </list>
    /// <b>Linux (musl)</b>:
    /// <list type="bullet">
    ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L18</item>
    ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L18</item>
    /// </list>
    /// </list>
    /// </remarks> 
    internal const int EINVAL = 0x16;

    /// <summary> Function not implemented (Errno: 38) </summary>
    /// <remarks>References: <br/>
    /// <list type="bullet">
    /// <item><b>macOS 12+</b>: (Errno: 78)<br/> https://github.com/apple/darwin-xnu/blob/main/bsd/sys/errno.h#L211</item>
    /// <item><b>FreeBSD 12+</b>: (Errno: 78)<br/> https://cgit.freebsd.org/src/tree/sys/sys/errno.h#n154</item>
    /// <b>Linux (glibc)</b>: (Errno: 38)<br/> 
    /// <list type="bullet">
    ///     <item>X64: https://codebrowser.dev/glibc/include/asm-generic/errno.h.html#_M/ENOSYS</item>
    ///     <item>ARM64: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/errno.h#L18</item>
    /// </list>
    /// <b>Linux (musl)</b>: (Errno: 38)<br/> 
    /// <list type="bullet">
    ///     <item>X64/ARM64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/errno.h#L38</item>
    /// </list>
    /// </list>
    /// </remarks>
    internal static int ENOSYS => 
        OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD() ? 0x4E :
        !OperatingSystem.IsLinux() ? throw new PlatformNotSupportedException("ENOSYS is only defined on Unix-like and Linux machines") :
        0x26;
    
    /// <summary>
    /// Too many symbolic links were encountered in resolving path. <br/> 
    /// OR <br/>
    /// path was a symbolic link, and flags specified <see cref="Library.O_NOFOLLOW"/> but not <see cref="Library.O_PATH"/>.
    /// </summary>
    /// <remarks>References: <br/>
    /// <list type="bullet">
    /// <item><b>macOS 12+</b>: (Errno: 62)<br/> https://github.com/apple/darwin-xnu/blob/main/bsd/sys/errno.h#L211</item>
    /// <item><b>FreeBSD 12+</b>: (Errno: 62)<br/> https://cgit.freebsd.org/src/tree/sys/sys/errno.h#n126</item>
    /// <b>Linux (glibc)</b>: (Errno: 40)<br/> 
    /// <list type="bullet">
    ///     <item>X64: https://codebrowser.dev/glibc/include/asm-generic/errno.h.html#_M/ELOOP</item>
    ///     <item>ARM64: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/errno.h#L21</item>
    /// </list>
    /// <b>Linux (musl)</b>: (Errno: 40)<br/> 
    /// <list type="bullet">
    ///     <item>X64/ARM64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/errno.h#L40</item>
    /// </list>
    /// </list>
    /// </remarks>
    internal static int ELOOP => 
        OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD() ? 0x3E :
        !OperatingSystem.IsLinux() ? throw new PlatformNotSupportedException("ELOOP is only defined on FreeBSD, macOS and Linux machines.") :
        0x28;

    /// <summary> Insufficient privileges (super user privileges are required). <br/> ERRNO: 1 </summary>
    /// <remarks> References: <br/>
    /// <list type="bullet">
    /// 
    /// <item> 
    /// <b>FreeBSD 12+</b>: https://github.com/freebsd/freebsd-src/blob/main/sys/sys/errno.h#L48 </item>
    /// 
    /// <item> 
    /// <b>macOS 12+</b>: https://github.com/apple-oss-distributions/xnu/blob/main/bsd/sys/errno.h#L90 
    /// </item>
    /// 
    /// <item>
    /// <b>Linux (glibc 2.28+)</b>: https://github.com/bminor/glibc/tree/master/sysdeps/mach/hurd/bits/errno.h#L226
    /// </item>
    /// 
    /// <item>
    /// <b>Linux (musl 1.2.5+)</b>: https://github.com/kraj/musl/blob/kraj/master/arch/generic/bits/errno.h#L1
    /// </item>
    /// 
    /// </list>
    /// </remarks>
    internal const int EPERM = 0x01;

    /// <summary> Permission denied. (Errno: 13) </summary>
    /// <remarks>
    /// <list type="bullet">
    /// References:
    /// <item> 
    /// <b>FreeBSD 12+</b>: https://github.com/freebsd/freebsd-src/blob/main/sys/sys/errno.h#L61
    /// </item>
    /// <item>
    /// <b>macOS 12+</b>: https://github.com/apple-oss-distributions/xnu/blob/main/bsd/sys/errno.h#L103
    /// </item>
    /// <item>
    /// <b>Linux (glibc 2.28+)</b>: https://github.com/bminor/glibc/blob/tree/master/sysdeps/mach/hurd/bits/errno.h#L238
    /// </item>
    /// <item>
    /// <b>Linux (musl 1.2.5+)</b>: https://elixir.bootlin.com/musl/v1.2.5/source/arch/generic/bits/errno.h#L13
    /// </item>
    /// </list>
    /// </remarks>
    internal const int EACCES = 0x0D;

    /// <summary> Interrupted by a signal; the call can be repeated. <br/> (Errno: 4) </summary>
    internal const int EINTR = 0x04;

    /// <summary> The system has too many open files. <br/> (Errno: 23) </summary>
    internal const int ENFILE = 0x17;

    /// <summary> The process has too many open files. <br/> (Errno: 24) </summary>
    internal const int EMFILE = 0x18;

    /// <summary> A program that is running can't be opened for writing. <br/> (Errno: 24) </summary>
    internal const int ETXTBSY = 0x1A;

    /// <summary> The file system is read-only. <br/> (Errno: 30)  </summary>
    internal const int EROFS = 0x1E;

    # endregion

    # region Windows Error codes

    // Reference: https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-erref/18d8fbe8-a967-4f1c-ae50-99ca8e491d2d
    internal const uint ERROR_FILE_NOT_FOUND = 0x00000002;
    internal const uint ERROR_PATH_NOT_FOUND = 0x00000003;
    internal const int ERROR_INVALID_HANDLE_VALUE = -1;
    internal const int ERROR_ACCESS_DENIED = 0x00000005;
    internal const int ERROR_TOO_MANY_OPEN_FILES = 0x00000004;
    internal const int ERROR_WRITE_PROTECT = 0x00000013;
    internal const int ERROR_SHARING_VIOLATION = 0x00000020;
    internal const int ERROR_FILENAME_EXCED_RANGE = 0x000000CE;
    internal const int ERROR_CANT_ACCESS_FILE = 0x00000780;

    # endregion
        
    /// <summary> Whether or not <paramref name="errno"/> indicates a request to open a symlink was refused. </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>Linux/macOS</b>: returns <see cref="ELOOP"/>. </item> 
    /// <item><b>FreeBSD</b>: returns <see cref="EMLINK"/>. </item>
    /// </list>
    /// </remarks>
    internal static bool IsRefusedSymlink(int errno) =>
        !OperatingSystem.IsWindows() && (errno == ELOOP || (OperatingSystem.IsFreeBSD() && errno == 31));

    /// <summary> 
    /// Returns the BCL <see cref="Exception"/> object that corresponds to a failed <c>lstat(2)</c>, <c>statx(2)</c> or <c>openat(2)</c> call. 
    /// </summary>
    internal static Exception ToException(int errno, string path)
    {
        var message = $"Failed to query '{path}' using lstat(2) / statx(2); Exit code: {errno}";

        if (errno == StatUnavailable) {
            return new PlatformNotSupportedException("libc does not provide the required stat function; SafePath needs glibc 2.28+ or musl 1.2.5+ on Linux.");
        }
        
        if (errno == ENOENT) { return new FileNotFoundException(message, path); }
        if (errno == ENOTDIR) { return new DirectoryNotFoundException(message); }
        if (errno is EACCES or EPERM) { return new UnauthorizedAccessException(message, new IOException(message, errno)); }
        if (errno == ENAMETOOLONG) { return new PathTooLongException(message); }

        return new IOException(message, errno);
    }
}
