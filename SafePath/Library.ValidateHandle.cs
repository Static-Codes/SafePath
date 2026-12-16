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

/// Extension functionality for <see cref="Library"/>.
public static partial class Library
{
    private static readonly Lazy<bool> _isGlibc = new(DetectGlibc);
    private static readonly Lazy<bool> _isMusl = new(DetectMusl);

    /// <summary> Whether or not the current host is a linux machine using musl libc. </summary>
    internal static bool IsMusl => _isMusl.Value;

    /// <summary> Whether or not the current host is a linux machine using GNU libc. </summary>
    internal static bool IsGlibc => _isGlibc.Value;

    /// <summary>
    /// Determines whether or not the current host is a linux machine using GNU libc.
    /// </summary>
    /// <returns><c>true</c> if the current host is a linux machine using GNU libc, otherwise <c>false</c></returns>
    private static bool DetectGlibc()
    {
        if (!OperatingSystem.IsLinux()) { return false; }

        // RuntimeInformation.RuntimeIdentifier returns "<os-version>-<rid>" instead of "<rid>-linux-gnu/ld-linux-<rid>...".
        // To reliably detect a glibc machine, "/proc/self/maps" is used.
        // This will contain "<rid>-linux-gnu/ld-linux-<rid>", if GNU libc is installed.
        try
        {
            return File.ReadLines("/proc/self/maps").Any(line => 
                line.Contains("/ld-linux", StringComparison.Ordinal)
            );
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Determines whether or not the current host is a linux machine using musl libc.
    /// </summary>
    /// <returns><c>true</c> if the current host is a linux machine using musl libc, otherwise <c>false</c></returns>
    private static bool DetectMusl()
    {
        if (!OperatingSystem.IsLinux()) { return false; }

        // RuntimeInformation.RuntimeIdentifier returns "<os-version>-<rid> instead of "linux-musl-<rid>".
        // To reliably detect a musl machine, /proc/self/maps is used.
        // This will contain "ld-musl-*" or "libc.musl-", if musl libc is installed.
        try
        {
            return File.ReadLines("/proc/self/maps").Any(line => 
                line.Contains("ld-musl-", StringComparison.Ordinal) || 
                line.Contains("libc.musl-", StringComparison.Ordinal)
            );
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
    /// <remarks> 
    /// The caller inherits <c>Handle</c> when its non-null. <br/>
    /// Please ensure this record (or it's handle) are properly disposed of after execution. 
    /// </remarks>
    /// <param name="Validation">
    /// The result of the validation attempt. <br/>
    /// Note: <c>Validation.IsValid</c> is true ONLY if <c>Handle</c> is not null.
    /// </param>
    /// <param name="Handle">
    /// A handle associated with the object that was validated, or null if validation failed.
    /// </param>
    public sealed record ValidatedHandleResult(PathValidationResult Validation, SafeFileHandle? Handle) : IDisposable
    {
        /// <summary> Disposes the underlying handle, if present. </summary>
        public void Dispose() { Handle?.Dispose(); }
    }

    /// <summary> Classifies the provided <paramref name="path"/>, attempts to open it, then verifies its handle is correct. </summary>
    /// <remarks>
    /// The result from <see cref="Validate"/> is a past representation, so its entirely possible that the contents were modified before it is re-opened. <br/><br/>
    /// This function is a security-focused extension to <see cref="Validate"/>. 
    /// It intends to provide irrefutable proof that the provided path, <b>was</b> and still <b>is</b> classified the same as declared by <see cref="Validate"/>. <br/><br/>
    /// 
    /// <b>Unix-Like:</b> <br/>
    /// Split into two categories:
    /// <list bullet="bullet">
    /// <item><b>Pre-classification</b> using <c>lstat(2)</c> / <c>statx(2)</c> to ensure edge cases such as truncation are handled. </item>
    /// <item><b>Post-classification validation</b> using <c>lstat(2)</c> / <c>statx(2)</c> on the <c>SafeFileHandle</c> associated with the path.</item>
    /// <br/><br/>
    /// <b>Note:</b> Post-classification operations will fail if the filetype, device and inode don't match; 
    /// this is checked by <see cref="SafeHandleMatchesFullPath"/>.<br/><br/>
    /// </list>
    /// 
    /// <b>Windows:</b> <br/>
    /// The following applies:
    /// <list type="bullet"> 
    /// <item>The final path of the <c>SafeFileHandle</c> must match the provided full path; this ensures symlink pass-throughs are rejected.</item>
    /// <item>Only regular files are opened; Directories, named pipes, sockets, devices, and symlinks are rejected.</item>
    /// <item>A path swapped for a named pipe can still block the open call; To avoid this, the disk file is never accessed. </item>
    /// 
    /// 
    /// <b>Notes:</b> 
    /// <item><c>ValidatePathHandle</c> follows symlinks because <c>File.OpenHandle</c> has no *NOFOLLOW FileOptions. </item>
    /// <item>
    /// To work around this, <see cref="SafeHandleMatchesFullPath"/> discards the path if it was swapped for a symlink 
    /// between it's collection (<c>Validate()</c>) and opening via <c>ValidatePathHandle()</c>.
    /// </item>
    /// </list>
    /// </remarks>
    /// <param name="path">The path to use for determination, and to open.</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to compare against the provided path.</param>
    /// <param name="access">The access requested on the handle, if not provided, defaults to read.</param>
    /// <param name="rejectSubscriptChars">
    /// Whether or not subscript characters should be rejected outright, with no exceptions; if not provided, defaults to <c>false</c>.</param>
    /// <returns>A <see cref="ValidatedHandleResult"/>, whose handle is only set if every check passed.</returns>
    /// <exception cref="ArgumentException"></exception>
    public static ValidatedHandleResult ValidatePathHandle(
        string path, 
        ValidationFlags requested, 
        FileAccess access = FileAccess.Read, 
        bool rejectSubscriptChars = false
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (rejectSubscriptChars && HasSubscriptChars(path)) { 
            throw new ArgumentException("The provided path contains invalid subscript character(s)"); 
        }

        // Null path characters result in truncation during marshalling for lstat(2) / statx(2).
        // Therefore, a path containing a null char is to be rejected.
        if (path.Contains('\0')) { 
            throw new ArgumentException("The provided path contains a null character."); 
        }

        TryGetFullPath(path, out string? fullPath);

        var identified = Identify(path, fullPath, out var identity);
        var failureReason = identity.FailureReason ?? Evaluate(requested, identified);

        if (failureReason is not null) { 
            return FailedValidationResult(requested, identified, fullPath, failureReason); 
        }
        
        if (fullPath is null) { 
            return FailedValidationResult(
                requested, 
                identified, 
                fullPath: null, 
                reason: "Failed to resolve the provided path to an absolute path on the disk."
            ); 
        }
        
        if (!identity.Exists) { return FailedValidationResult(requested, identified, fullPath, "the path does not exist"); }

        if (identity.IsSymlink || identity.FileType != UnixFileType.RegularFile)
        {
            var found = identity.IsSymlink ? "a symlink" : identity.FileType.ToString();
            return FailedValidationResult(requested, identified, fullPath, $"only regular files can be opened, found {found}");
        }

        SafeFileHandle? handle = null;
        try
        {
            handle = File.OpenHandle(
                path: fullPath, 
                mode: FileMode.Open, 
                access, 
                share: FileShare.ReadWrite | FileShare.Delete, FileOptions.None
            );

            if (!SafeHandleMatchesFullPath(handle, fullPath, identity))
            {
                handle.Dispose();
                var reason = "the path had changed between validation and opening; The handle was safely disposed";
                return FailedValidationResult(requested, identified, fullPath, reason);
            }

            return new ValidatedHandleResult(new PathValidationResult(true, requested, identified, fullPath, null), handle);
        }
        catch (Exception ex)
        {
            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(ValidatePathHandle)}(\"{path}\")");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif

            handle?.Dispose();
            return FailedValidationResult(requested, identified, fullPath, $"the file could not be opened ({ex.GetType().Name})");
        }
    }

    /// <summary> Builds a <see cref="ValidatedHandleResult"/> object to gracefully handle failed validation attempts.</summary>
    /// <remarks> This object will have a null handle, caller bewarned. </remarks>
    /// <param name="requested">The desired <c>ValidationFlags</c> to compare against the provided path.</param>
    /// <param name="identified">The <c>ValidationFlags</c> that apply to the provided path.</param>
    /// <param name="fullPath">The absolute path resolved by <c>Path.GetFullPath()</c>, or <c>null</c>.</param>
    /// <param name="reason">The reason the initial call was refused.</param>
    /// <returns>A <see cref="ValidatedHandleResult"/> whose <c>Handle</c> is null.</returns>
    private static ValidatedHandleResult FailedValidationResult(ValidationFlags requested, ValidationFlags identified, string? fullPath, string reason)
    {
        return new ValidatedHandleResult(
            new PathValidationResult(
                IsValid: false, 
                requested, 
                identified, 
                fullPath, 
                reason
            ), Handle: null);
    }

    /// <summary> 
    /// <b>Windows:</b><br/>
    /// Returns <c>true</c> if: The <paramref name="handle"/>'s final path matches <paramref name="fullPath"/>.
    /// <br/><br/>
    /// <b>Unix-like:</b><br/>
    /// Returns <c>true</c> if:<br/>
    /// <list type="bullet">
    /// <item>The managed fstat call exits with a 0 status code. </item>
    /// <item>The returned mode is verifiably <see cref="S_IFREG"/>. </item>
    /// <item>The marshalled stat struct's dev and ino bits match the provided PathIdentity's values. </item>
    /// </list>otherwise <c>false</c>
    /// </summary>
    /// <remarks>
    /// <b>Unix-Like:</b> The <paramref name="handle"/> must be a <see cref="UnixFileType.RegularFile"/> 
    /// with the same Dev and Ino values as <paramref name="identity"/>. <br/>
    /// <b>Windows:</b> The final path of the <paramref name="handle"/> must resolve to <paramref name="fullPath"/>.
    /// This is checked using <see cref="TryGetSafeFileHandleFinalPathWindows"/> and <see cref="TryGetFullWindowsPath"/> respectively. <br/><br/>
    /// <b>Notes:</b> 
    /// <list type="bullet"> 
    /// <item>Mapped network drives and substituted drives on Windows resolve to a different final path, so they will return <c>false</c>.</item>
    /// <item><b>Reference:</b> https://ss64.com/nt/subst.html</item>
    /// </list>
    /// </remarks>
    /// <param name="handle">The <c>SafeFileHandle</c> that was just opened by <see cref="ValidatePathHandle"/>.</param>
    /// <param name="fullPath">The absolute path that was opened by <see cref="ValidatePathHandle"/>.</param>
    /// <param name="identity">The <see cref="PathIdentity"/> resolved before calling <see cref="ValidatePathHandle"/>.</param>
    internal static bool SafeHandleMatchesFullPath(SafeFileHandle handle, string fullPath, PathIdentity identity)
    {
        // Checks that a newly opened handle's final path matches "fullPath".
        if (OperatingSystem.IsWindows())
        {
            var received = TryGetSafeFileHandleFinalPathWindows(handle);
            var expected = TryGetFullWindowsPath(fullPath);

            return received is not null && 
                   expected is not null && 
                   string.Equals(received, expected, StringComparison.OrdinalIgnoreCase);
        }

        // Checks:
        // The managed fstat call exits with a 0 status code.
        // The returned mode is verifiably S_IFREG
        // The marshalled stat struct's dev and ino bits match the provided PathIdentity's values.
        return FStatManaged(handle, out var st) == 0
            && ToUnixFileType(st.st_mode) == UnixFileType.RegularFile
            && st.st_dev == identity.Dev
            && st.st_ino == identity.Ino;
    }

    /// <summary> The AT_EMPTY_PATH flag instructs statx(2) to use the file's descriptor, this mimicks fstat(2). </summary> 
    /// <remarks> Reference: https://www.man7.org/linux/man-pages/man2/link.2.html#:~:text=AT%5FEMPTY%5FPATH </remarks>
    private const int AT_EMPTY_PATH = 0x1000;

    /// <summary>
    /// Checks whether or not <paramref name="handle"/> is invalid, if so, and the handle is still open, it is then closed.
    /// </summary>
    /// <param name="handle">The <c>SafeFileHandle</c> object open by <see cref="FStatManaged"/>.</param>
    /// <returns><c>true</c> if the <paramref name="handle"/> became stale and was closed, otherwise <c>false</c></returns>
    private static bool ClosedBecauseStale(this SafeFileHandle handle)
    {
        // Preventing a stale handle which may expose untrusted code per:
        // https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.safehandle.dangerousgethandle?view=net-8.0#:~:text=Using%20the%20DangerousGetHandle
        if (handle.IsInvalid)
        {
            if (!handle.IsClosed) { handle.Close(); }
            
            # if DEBUG
                Console.WriteLine($"The handle opened in {nameof(FStatManaged)} has become stale.");
            # endif
            return true;
        }
        return false;
    }

    /// <summary> A managed wrapper around <c>statx(2)</c> (Linux) and <c>fstat(2)</c> (Unix-like) using an open handle and the same layouts as <see cref="LStatManaged"/>. </summary>
    /// <remarks>
    /// <b>Windows:</b> POSIX mode bits are not supported on NT, so this will always throw a <c>PlatformNotSupportedException</c>. <br/>
    /// <b>Linux:</b> Calls <c>StatxNativeLinux(dirfd: fd, pathname: string.Empty, flags: AT_EMPTY_PATH, mask: STATX_MASK, buffer)</c>. <br/>
    /// This function returns an identical buffer to that of <see cref="LStatManaged"/>. <br/>
    /// <b>macOS 12+ (ARM64 [Silicon]) &amp; FreeBSD 12+ (ARM64/X64):</b> <see cref="FStatNativeOtherUnix"/> <br/>
    /// <b>macOS (X64 [Intel]):</b> <c>fstat$INODE64</c>; for rationale see the XDoc comments on <see cref="FStatNativeIntelMac"/>. 
    /// </remarks>
    /// <param name="handle">An open <c>SafeFileHandle</c> object associated with a <see cref="ValidatedHandleResult"/>.</param>
    /// <param name="result">The fields decoded from the kernel; these are only valid if set to <c>0</c>.</param>
    /// <returns><c>0</c> on success, otherwise the error number of the failed call, or <c>-1</c> if the error number was not found.</returns>
    /// <exception cref="PlatformNotSupportedException"/>
    internal static int FStatManaged(SafeFileHandle handle, out Stat result)
    {
        ArgumentNullException.ThrowIfNull(handle, nameof(handle));
        result = default;

        if (OperatingSystem.IsWindows()) {
            throw new PlatformNotSupportedException($"{nameof(FStatManaged)} is not valid on Windows; POSIX mode bits are not supported by the NT Kernel.");
        }

        if (CurrentLayout is null) { 
            #if DEBUG
                Console.WriteLine($"Failed to resolve {nameof(Library.CurrentLayout)} for {RuntimeInformation.OSDescription}");
            #endif
            return -1; 
        }

        var buffer = new byte[StatBufferSize];

        var nativeCall = OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD() ? "fstat(2)" : 
                         OperatingSystem.IsLinux() ? "statx(2)" : 
                         nameof(FStatManaged); 

        // Set to true by handle.DangerousAddRef on success.
        var referenced = false;
        try 
        {
            handle.DangerousAddRef(ref referenced);

            if (handle.ClosedBecauseStale()) { return -1; }
        
            var fd = (int)handle.DangerousGetHandle();

            if (handle.ClosedBecauseStale()) { return -1; }

            var exitCode =
                OperatingSystem.IsLinux() ?
                    StatxNativeLinux(
                        dirfd: fd,
                        pathname: string.Empty,
                        flags: AT_EMPTY_PATH,
                        mask: STATX_MASK,
                        buffer
                ) : IsIntelMac ?
                        FStatNativeIntelMac(fd, buffer) :
                        FStatNativeOtherUnix(fd, buffer);

            if (exitCode != 0)
            {
                // Marshalling the last known PInvoke error if fstat(2) returned a non-zero exit code.
                var errorNumber = Marshal.GetLastPInvokeError();
                return errorNumber == 0 ? -1 : errorNumber;
            }
        
            return TryDecode(CurrentLayout.Value, buffer, out result) ? 0 : -1;
        
        }

        catch (Exception ex)
        {
            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nativeCall}");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif
            
            return -1;
        }

        finally
        {
            if (referenced) { 
                handle.DangerousRelease(); 
            }
        }


    }


    /// <summary>
    /// An unsafe call to the native <c>GetFinalPathNameByHandleW</c> functions from the Windows kernel.
    /// </summary>
    /// <remarks> The value returned will be anywhere from 0 to 32767. </remarks>
    /// <param name="handle">The <c>SafePathHandle</c> whose final path is to be determined.</param>
    /// <param name="buffer">A buffer to which <paramref name="handle"/>'s final path will be written.</param>
    /// <returns>A unsigned 32-bit integer representing the length of the resolved final path. </returns>
    [SupportedOSPlatform("windows")]
    private static uint GetFinalPathForSafeFileHandleWindows(SafeFileHandle handle, char[] buffer)
    {
        unsafe {
                fixed (char* p = buffer) { 
                    return GetFinalPathNameByHandleNativeWindows(handle, p, (uint)buffer.Length, 0); 
                }
            }
    }

    /// <summary> Reads the final path associated with an open <c>SafeFileHandle</c>. </summary>
    /// <param name="handle">An open <c>SafeFileHandle</c>.</param>
    /// <returns>The path with any Windows Namespace prefixes removed, or <c>null</c> if the path couldn't be read.</returns>
    [SupportedOSPlatform("windows")]
    private static string? TryGetSafeFileHandleFinalPathWindows(SafeFileHandle handle)
    {
        try
        {
            var buffer = new char[520];
            uint length = GetFinalPathForSafeFileHandleWindows(handle, buffer);

            if (length > buffer.Length)
            {
                buffer = new char[length];
                length = GetFinalPathForSafeFileHandleWindows(handle, buffer);
            }

            return length == 0 || length > buffer.Length ? null : SanitizeFinalPathWindows(new string(buffer, 0, (int)length));
        }
        catch (Exception ex)
        {
            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(TryGetSafeFileHandleFinalPathWindows)}");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif
            return null;
        }
    }

    /// <summary>
    /// An unsafe call to the native <c>GetLongPathNameW</c> functions from the Windows kernel.
    /// </summary>
    /// <remarks> The value returned will be anywhere from 0 to 32767. </remarks>
    /// <param name="path">The path whose length is to be determined.</param>
    /// <param name="buffer">A buffer to which <paramref name="path"/> will be written.</param>
    /// <returns>A unsigned 32-bit integer representing the length of the provided path. </returns>
    [SupportedOSPlatform("windows")]
    private static uint GetWindowsLongPathLength(string path, char[] buffer)
    {
        unsafe {
            fixed (char* p = buffer) { 
                return GetLongPathNameNativeWindows(path, p, (uint)buffer.Length); 
            }
        }
    }
    
    /// <summary>
    /// Expands the provided Windows filepath, allowing for valid comparisons between an absolute path and a <c>SafeFileHandle</c>'s final path.
    /// </summary>
    /// <remarks>
    /// While very uncommon in modern setups, TryGetFullWindowsPath has the added benefit of expanding MS-DOS "8.3" filenames. <br/>
    /// Reference: https://en.wikipedia.org/wiki/8.3_filename
    /// </remarks>
    /// <param name="path">The path to use for resolution.</param>
    /// <param name="ignoreStandardMaxPathLimit">
    /// Whether or not the 260 character limit for Windows paths should be ignored, this is NOT recommended.
    /// </param>
    /// <returns>The expanded/normalized path without namespace prefixes, or <c>null</c>, if not resolved.</returns>
    /// <exception cref="PlatformNotSupportedException"/>
    [SupportedOSPlatform("windows")]
    private static string? TryGetFullWindowsPath(string path, bool ignoreStandardMaxPathLimit = false)
    {
        if (!ignoreStandardMaxPathLimit && path.Length > 260) {
            throw new InvalidOperationException("Windows file paths may not be more than 260 characters.");
        }

        char[] buffer;
        uint length;
        try
        {
            buffer = new char[260];
            length = GetWindowsLongPathLength(path, buffer);
        }

        catch (Exception ex)
        {
            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(TryGetFullWindowsPath)}(\"{path}\")");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif
            return null;
        }

        // GetWindowsLongPathLength doesnt cap the resolved path, since Windows TECHNICALLY supports paths up to 32767 chars.
        // If the resolved path's length is greater than the supported 260 chars, and ignoreStandardMaxPathLimit is false, execution ends.
        if (length == 0 || length > buffer.Length && !ignoreStandardMaxPathLimit) {
            throw new ArgumentException(
                string.Join(Environment.NewLine, [
                    "The length of the resolved path is invalid.",
                    $"Expected a valid between 1 and {(ignoreStandardMaxPathLimit ? 32767 : 260)}, received: {length}."
                ]));
        }

        // If this block is entered, ignoreStandardMaxPathLimit is known to be true, therefore the max path length enforced is 32767.
        while (length > buffer.Length)
        {
            if (length > 32767) {
                throw new ArgumentException($"The resolved path length ({length}) exceeds the maximum supported length of 32767.");
            }

            buffer = new char[length];
            length = GetWindowsLongPathLength(path, buffer);

            if (length == 0) {
                throw new ArgumentException($"The length of the resolved path is invalid; expected at least 1, received: {length}.");
            }
        }
        
        return SanitizeFinalPathWindows(new string(buffer, 0, (int)length));
    }

       
    /// <summary> Removes any Windows device namespace prefix present in <paramref name="finalPath"/></summary>
    /// <param name="finalPath">A path as returned by GetFinalPathNameByHandle.</param>
    /// <returns>The sanitized final path.</returns>
    [SupportedOSPlatform("windows")]
    internal static string SanitizeFinalPathWindows(string finalPath)
    {
        if (finalPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) { return @"\\" + finalPath[8..]; }
        if (finalPath.StartsWith(@"\\?\", StringComparison.Ordinal)) { return finalPath[4..]; }
        return finalPath;
    }

    /// <summary> 
    /// A native fstat(2) call for:
    /// <list type="bullet">
    /// <item><b>macOS</b> 12+ <b>[ARM64]</b> (Silicon)</item>
    /// <item><b>FreeBSD</b> 12+ <b>[X64]</b></item>
    /// <item><b>FreeBSD</b> 12+ <b>[ARM64]</b></item> 
    /// </list>
    /// </summary>
    /// <remarks> 
    /// The <c>$INODE64</c> symbols are resolved automatically by the kernel in all three of these platform/architecture combos. <br/> <br/>
    /// References: <br/>
    /// <list type="bullet">
    /// <item>macOS 12.7: https://man.freebsd.org/cgi/man.cgi?query=fstat%26apropos=0%26sektion=2%26manpath=macOS+12.7.3%26format=html</item>
    /// 
    /// <item>macOS 26.7: https://man.freebsd.org/cgi/man.cgi?query=fstat%26apropos=0%26sektion=2%26manpath=macOS+26.7%26format=html</item>
    /// 
    /// <item>FreeBSD 12.0: https://man.freebsd.org/cgi/man.cgi?query=fstat%26apropos=0%26sektion=2%26manpath=FreeBSD+12.0-RELEASE%26format=html</item>
    /// 
    /// <item>FreeBSD 15.2-Stable: https://man.freebsd.org/cgi/man.cgi?query=fstat%26apropos=0%26sektion=2%26manpath=FreeBSD+15.2-STABLE%26format=html</item>
    /// </list>
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "fstat", SetLastError = true)]
    private static partial int FStatNativeOtherUnix(int fd, [In, Out] byte[] buffer);

    /// <summary> A native <c>fstat(2)</c> call on macOS x64 (Intel) machines. </summary>
    /// <remarks>The inclusion of <b>"$INODE64"</b> in the <c>EntryPoint</c> ensures that <b>_DARWIN_FEATURE_64_BIT_INODE</b> is defined. <br/>
    /// Reference: https://man.freebsd.org/cgi/man.cgi?query=stat&amp;apropos=0&amp;sektion=2&amp;manpath=macOS+26.7&amp;format=html#:~:text=%2F%2A%20when%20%5FDARWIN%5FFEATURE%5F64%5FBIT%5FINODE%20is%20defined%20%2A%2F
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "fstat$INODE64", SetLastError = true)]
    private static partial int FStatNativeIntelMac(int fd, [In, Out] byte[] buffer);


    
    /// <summary> A native <c>GetFinalPathNameByHandleW</c> call on Windows X64 machines. </summary>
    /// <param name="hFile">A handle to a file or directory.</param>
    /// <param name="lpszFilePath">A pointer to a buffer that receives the path of hFile.</param>
    /// <param name="cchFilePath">The size of lpszFilePath, in TCHARs. This value must include a NULL termination character.</param>
    /// <param name="dwFlags">
    /// Supported flags
    /// <list type="bullet">
    /// <item><c>dwFlags: 0</c> -> <b>FILE_NAME_NORMALIZED / VOLUME_NAME_DOS</b> - Return the normalized drive name with the drive letter. </item>
    /// <item><c>dwFlags: 1</c> -> <b>VOLUME_NAME_GUID</b> - Return the path with a volume GUID path instead of the drive name. </item>
    /// <item><c>dwFlags: 4</c> -> <b>VOLUME_NAME_NONE</b> - Return the NT device object path. </item>
    /// <item><c>dwFlags: 8</c> -> <b>FILE_NAME_OPENED</b> - Return the opened file name (not normalized). </item>
    /// </list>
    /// </param>
    /// <remarks> Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfinalpathnamebyhandlew </remarks>
    /// <returns>If the function succeeds, the return value is the length of the string received by lpszFilePath, in TCHARs. <br/> 
    /// This value does not include the size of the terminating null character.
    /// </returns>
    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true)]
    private static unsafe partial uint GetFinalPathNameByHandleNativeWindows(
        SafeFileHandle hFile, char* lpszFilePath, uint cchFilePath, uint dwFlags
    );

    
    
    /// <summary> A native <c>GetLongPathNameW</c> call on Windows X64 machines. </summary>
    /// <param name="shortPath">
    /// The path to be converted. <br/>
    /// By default, the name is limited to MAX_PATH characters. 
    /// To extend this limit to 32,767 wide characters, prepend "\\?\" to the path. 
    /// </param>
    /// <param name="buffer">The size of the buffer lpszLongPath points to, in TCHARs.</param>
    /// <param name="lpszLongPath">
    /// A pointer to the buffer to receive the long path. <br/>
    /// You can use the same buffer you used for the lpszShortPath parameter.
    /// </param>
    /// <remarks>Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getlongpathnamew </remarks>
    /// <returns>
    /// If the function succeeds, the return value is the length, in TCHARs, of the string copied to lpszLongPath, not including the terminating null character. <br/> <br/>
    /// 
    /// If the lpszLongPath buffer is too small to contain the path, the return value is the size, in TCHARs, of the buffer that is required to hold the path and the terminating null character. <br/> <br/>
    ///
    /// If the function fails for any other reason, such as if the file does not exist, the return value is zero. 
    /// To get extended error information, call GetLastError.
    /// </returns>
    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", EntryPoint = "GetLongPathNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial uint GetLongPathNameNativeWindows(string shortPath, char* buffer, uint lpszLongPath);
}
