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

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace SafePath;

/// 
/// The file contains hardened path traversal logic for the following Unix-like and Linux platforms: <br/>
/// - FreeBSD 12+ [X64 and ARM64]
/// - macOS 12+ [X64 and ARM64] 
/// - Linux 5.5 or older [X64 and ARM64] (Glibc 2.28+ or Musl 1.2.5+) 
///
public static partial class Library
{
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
    /// path was a symbolic link, and flags specified <see cref="O_NOFOLLOW"/> but not <see cref="O_PATH"/>.
    /// </summary>
    /// /// <remarks>References: <br/>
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

    /// <summary> 
    /// Obtains a file descriptor without opening the associated file.
    /// </summary>
    /// <remarks>References: <br/>
    /// <list type="bullet">
    /// <item><b>Linux only.</b> On FreeBSD this value is O_VERIFY.</item>
    /// <item><b>Linux (glibc)</b>:
    ///     <list type="bullet">
    ///     <item>X64: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/__O_PATH</item>
    ///     <item>ARM64: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/fcntl.h#L88</item>
    ///     </list>
    /// </item>
    /// <item><b>Linux (musl)</b>:
    ///     <list type="bullet">
    ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L18</item>
    ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L18</item>
    ///     </list>
    /// </item>
    /// </list>
    /// </remarks> 
    internal const int O_PATH = 0x200000;

    /// <summary> Fail if not directory. </summary>
    /// <remarks>
    /// Passed to openat(2) and openat2(2) <br/>
    /// References: <br/>
    /// <list type="bullet">
    /// <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n117</item>
    /// <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L153</item>
    /// <item><b>Linux (glibc)</b>:
    ///     <list type="bullet">
    ///     <item>X64: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/__O_DIRECTORY</item>
    ///     <item>ARM64: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/fcntl.h#L57</item>
    ///     </list>
    /// </item>
    /// <item><b>Linux (musl)</b>:
    ///     <list type="bullet">
    ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L10</item>
    ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L10</item>
    ///     </list>
    /// </item>
    /// </list>
    /// </remarks>
    internal static int O_DIRECTORY =>
        OperatingSystem.IsFreeBSD() ? 0x20000 :
        OperatingSystem.IsMacOS() ? 0x00100000 : 
        ThrowIfNotLinuxOrGetLinuxDirectoryFlag();
    
    /// <summary>
    /// Checks if the current host is a Linux x64 or ARM64 machine. <br/>
    /// A <see cref="PlatformNotSupportedException"/> is thrown if not. 
    /// </summary>
    /// <returns>If no exception is thrown, the appropriate <c>O_DIRECTORY</c> constant is returned. </returns>
    /// <exception cref="PlatformNotSupportedException"></exception>
    private static int ThrowIfNotLinuxOrGetLinuxDirectoryFlag()
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64)) {
            throw new PlatformNotSupportedException("O_DIRECTORY is only defined on FreeBSD, macOS and Linux machines.");
        }

        return GetOpenDirectoryFlagLinux(RuntimeInformation.ProcessArchitecture);
    }

    /// <summary> Conditionally returns the appropriate constant for <see cref="O_DIRECTORY"/> on Linux X64 and ARM64 respectively. </summary>
    internal static int GetOpenDirectoryFlagLinux(Architecture architecture) => architecture == Architecture.Arm64 ? 0x4000 : 0x10000;

    /// <summary> 
    /// An alias of <c>O_EXEC</c> for FreeBSD only (not to be confused with <see cref="O_CLOEXEC"/>). <br/>
    /// 
    /// Opens a directory for metadata resolution only when the execute bit (x) is present, but not the read bit (r).
    /// Use of O_PATH for regular files is to provide the equivalent of POSIX.1's O_EXEC functionality.
    /// </summary>
    /// <remarks> Reference: https://www.man7.org/linux/man-pages/man2/open.2.html#:~:text=One%20use%20of </remarks>
    internal const int O_SEARCH = 0x40000;

    /// <summary> The open flags passed to openat(2) and openat2(2).  </summary>
    /// <remarks>References: <br/>
    /// <b>Linux (glibc and musl)</b>: <br/>
    /// <see cref="O_PATH"/> | <see cref="O_DIRECTORY"/> | <see cref="O_NOFOLLOW"/> | <see cref="O_CLOEXEC"/> <br/>
    /// <b>FreeBSD 12+</b>: <br/>
    /// <see cref="O_SEARCH"/> | <see cref="O_DIRECTORY"/> | <see cref="O_NOFOLLOW"/> | <see cref="O_CLOEXEC"/> <br/>
    /// <b>macOS 12+</b>: <br/>
    /// <see cref="O_RDONLY"/> | <see cref="O_DIRECTORY"/> | <see cref="O_NOFOLLOW"/> | <see cref="O_CLOEXEC"/>
    /// </remarks>      
    [UnsupportedOSPlatform("windows")]
    internal static int DirectoryOpenFlags =>
        true switch 
        {
            _ when OperatingSystem.IsLinux() => O_PATH | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC,
            _ when OperatingSystem.IsFreeBSD() => O_SEARCH | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC,
            _ => O_RDONLY | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC,
        };

    /// <summary> Resolves the <c>nint</c> associated with <paramref name="handle"/>. </summary>
    /// <param name="handle">The <see cref="SafeFileHandle"/> to resolve. </param>
    /// <returns>The resolved <c>nint</c> cast to an <c>Int32</c></returns>
    internal static int GetRawHandle(this SafeFileHandle handle) => handle.DangerousGetHandle().ToInt32();

    #pragma warning disable CS0419 // Ambiguous reference in cref attribute
    
    /// <summary> A managed wrapper around <c>openat(2)</c> on Linux machines, both Glibc and Musl. </summary>
    /// <remarks> Unlike <see cref="OpenAtManaged"/>, this method refuses symlinks, named pipes, and block devices. </remarks>
    /// <param name="fullPath">The path to use for the call to <c>openat(2)</c></param>
    /// <param name="access">A <see cref="FileAccess"/> member for the desired permission(s). </param>
    /// <param name="handle">
    /// An int representing either the file handle that was opened with this call, or the error number returned by the kernel.
    /// </param>
    /// <returns>Zero for a successful call, or a non-zero code representing the error number returned by the kernel.</returns>
    
    #pragma warning restore CS0419 // Ambiguous reference in cref attribute

    [UnsupportedOSPlatform("windows")]
    internal static int OpenAtManagedByWalking(string fullPath, FileAccess access, out SafeFileHandle? handle)
    {
        handle = null;

        var segments = fullPath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Blocking relative paths, directories, or relative segments.
        var isInvalidState = !fullPath.StartsWith('/') || 
                            fullPath.EndsWith('/')     || 
                            segments.Length == 0       || 
                            segments.Any(seg => seg is "." or "..");
        
        if (isInvalidState) { return EINVAL; }

        // Starting at the current system root.
        var activeHandle = OpenAtNativeUnix(AT_FDCWD, "/", DirectoryOpenFlags);

        // If the handle is invalid before the traversal process begins, it's disposed and the error code provided is returned. 
        if (activeHandle.IsInvalid) { return DisposeHandleAndReturnError(activeHandle); }

        try
        {
            // Recursively calling openat(2) on each segment using DirectoryOpenFlags, if an error is returned, the handle is disposed.
            // If the segmentHandle is valid, it's assigned to activeHandle then disposed.
            foreach (var segment in segments[..^1])
            {
                var segmentHandle = OpenAtNativeUnix(
                    fd: activeHandle.GetRawHandle(), 
                    path: segment, 
                    oflag: DirectoryOpenFlags
                );

                if (segmentHandle.IsInvalid) { return DisposeHandleAndReturnError(segmentHandle); }
            
                activeHandle.Dispose();
                activeHandle = segmentHandle;
            }

            var finalHandle = OpenAtNativeUnix(
                fd: activeHandle.GetRawHandle(), 
                path: segments[^1], 
                oflag: GetUnixOpenFlags(access)
            );

            if (finalHandle.IsInvalid) { return DisposeHandleAndReturnError(finalHandle); }
            

            // Now that all path segments have been validated, it is safe to assume finalHandle is a handle to fullPath, and fullPath is a regular file.
            handle = finalHandle;
            return 0;
        }
        
        finally {
            // Disposing the active handle now that handle has been aside.
            activeHandle.Dispose();
        }
    }

    /// <summary> Disposes <paramref name="handle"/> </summary>
    /// <param name="handle">The <see cref="SafeFileHandle"/> resolved from fullPath. </param>
    /// <returns>Zero for a successful call, or a non-zero code representing the error number returned by the kernel.</returns>
    [UnsupportedOSPlatform("windows")]
    private static int DisposeHandleAndReturnError(SafeFileHandle handle)
    {
        var errorNumber = Marshal.GetLastPInvokeError();
        handle.Dispose();
        return errorNumber == 0 ? -1 : errorNumber;
    }
}