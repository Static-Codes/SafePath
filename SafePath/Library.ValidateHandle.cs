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

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using static SafePath.Library.OpenAt2Native;
using static SafePath.NativeError;

namespace SafePath;

/// Cross-platform handle validation logic to ensure the file associated with the provided path was not swapped. <br/>            
/// <list type="termdef">
///     <item>
///         <term><b>Windows</b></term>
///         <description>Uses <see cref="FileIdInfo.Identifier"/>.</description>
///     </item>
///     <item>
///         <term><b>Unix/Linux: </b></term>
///         <description>Uses <see cref="Stat.st_ino"/>.</description>
///     </item>
/// </list>
public static partial class Library
{
    private static readonly Lazy<bool> _isGlibc = new(DetectGlibc);
    private static readonly Lazy<bool> _isMusl = new(DetectMusl);

    [UnsupportedOSPlatform("windows")]
    private static readonly Lazy<Version> _kernelVersion = new(Environment.OSVersion.Version);

    /// <summary> Whether or not the current host is a linux machine using musl libc. </summary>
    internal static bool IsMusl => _isMusl.Value;

    /// <summary> Whether or not the current host is a linux machine using GNU libc. </summary>
    internal static bool IsGlibc => _isGlibc.Value;

    /// <summary> A <see cref="Version"/> object representing the current Unix-like or Linux kernel version. </summary>
    /// <exception cref="PlatformNotSupportedException"/>
    [UnsupportedOSPlatform("windows")]
    internal static Version KernelVersion => _kernelVersion.Value;

    /// <summary> Whether or not the current machine is running a modern Linux kernel (5.6 and newer). </summary>
    internal static bool IsModernLinuxKernel => OperatingSystem.IsLinux() && KernelVersion >= new Version(major: 5, minor: 6);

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

    #pragma warning disable CS0419 // Ambiguous reference in cref attribute

    /// <summary> Represents the result of a call to <see cref="ValidatePathHandle"/> </summary>
    /// <remarks> 
    /// The caller inherits <paramref name="Handle"/> when its non-null. <br/>
    /// Please ensure this record (or it's handle) are properly disposed of after execution. 
    /// </remarks>
    /// <param name="Validation">
    /// The result of the validation attempt. <br/>
    /// Note: <see cref="PathValidationResult.IsValid"/> is <c>true</c> ONLY if <paramref name="Handle"/> is not null.
    /// </param>
    /// <param name="Handle">
    /// A handle associated with the object that was validated, or null if validation failed.
    /// </param>
    public sealed record ValidatedHandleResult(PathValidationResult Validation, SafeFileHandle? Handle) : IDisposable
    {
        /// <summary> Disposes the underlying handle, if present. </summary>
        public void Dispose() { Handle?.Dispose(); }
    }

    #pragma warning restore CS0419 // Ambiguous reference in cref attribute

    /// <summary> Classifies the provided <paramref name="path"/>, attempts to open it, then verifies its handle is correct. </summary>
    /// <remarks>
    /// The result from <see cref="Validate"/> is a past representation, so its entirely possible that the contents were modified before it is re-opened. <br/><br/>
    /// This function is a security-focused extension to <see cref="Validate"/>. <br/><br/>
    /// 
    /// <b>Platform Independent Notes</b>: <br/><br/>
    /// 
    /// <list type="bullet">
    /// <item>
    /// It proves that the returned <see cref="ValidatedHandleResult.Handle"/> is the regular file that is not the target of a symlink.
    /// </item>
    /// 
    /// <item> This doesn't prevent the file from having its contents modified. </item>
    /// 
    /// <item> A hard-link being created in place of path, will not be rejected; caller bewarned. </item>
    /// 
    /// <item> A path that cannot be opened is <b>not</b> an exception. <br/> </item>
    /// 
    /// <item>
    /// In such a case, <see cref="ValidatedHandleResult.Handle"/> is null and <see cref="ValidatedHandleResult.Validation"/> 
    /// will hold a <see cref="PathValidationResult.FailureReason"/> string. <br/>
    /// </item>
    /// 
    /// <item>
    /// Exceptions are only thrown for invalid arguments.
    /// </item>
    /// </list> <br/> <br/>
    /// 
    /// <b>Unix-Like:</b> <br/>
    /// Split into two categories:
    /// <list bullet="bullet">
    /// <item><b>Pre-classification</b> using <c>lstat(2)</c> / <c>statx(2)</c> to ensure edge cases such as truncation are handled. </item>
    /// <item><b>Post-classification validation</b> using <c>lstat(2)</c> / <c>statx(2)</c> on the <c>SafeFileHandle</c> associated with the path.</item>
    /// <br/><br/>
    /// <b>Note:</b> Post-classification operations will fail if the filetype, device and inode don't match; 
    /// this is checked by <see cref="SafeFileHandleMatchesFullPath"/>.<br/><br/>
    /// </list>
    /// 
    /// <b>Windows:</b> <br/>
    /// The following applies:
    /// <list type="bullet"> 
    /// <item>The handle's volume serial number and 128-bit file ID must match those recorded at classification.</item>
    /// <item>The final path of the <c>SafeFileHandle</c> must match the provided full path; this ensures linked parents are rejected.</item>
    /// <item>Only regular files are opened; Directories, named pipes, sockets, devices, and symlinks are rejected.</item>
    /// <item>A path swapped for a named pipe can still block the open call; To avoid this, the disk file is never accessed. </item>
    /// 
    /// 
    /// <b>Notes:</b> 
    /// <item>A link in the final component is opened as the link itself and refused. </item>
    /// <item>
    /// Linked parents are still followed by the open call, and only rejected afterwards by <see cref="SafeFileHandleMatchesFullPath"/>.
    /// </item>
    /// </list>
    /// </remarks>
    /// <param name="path">The path to use for determination, and to open.</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to compare against the provided path.</param>
    /// <param name="access">The access requested on the handle, if not provided, defaults to read.</param>
    /// <param name="rejectSubAndSuperscriptChars">
    /// Whether or not subscript and superscript chars should be rejected outright, with no exceptions; defaults to <c>false</c>.
    /// </param>
    /// <returns>A <see cref="ValidatedHandleResult"/>, whose handle is only set if every check has passed.</returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="InvalidCastException"/>
    /// <exception cref="PathTooLongException"/>
    public static ValidatedHandleResult ValidatePathHandle(
        string path, 
        ValidationFlags requested, 
        FileAccess access = FileAccess.Read, 
        bool rejectSubAndSuperscriptChars = false
    ) => ValidatePathHandleCore(path, requested, access, rejectSubAndSuperscriptChars);

    /// <summary> 
    /// Opens the file using <c>FullPath</c> from <paramref name="validated"/>. <br/>
    /// If the file at <c>FullPath</c> was swapped, execution is haulted, and the <see cref="ValidatedHandleResult.Handle"/> will be null.
    /// </summary>
    /// 
    /// <remarks>
    /// This override takes a <see cref="PathValidationResult"/> which is returned by <see cref="Validate"/>. <br/> <br/>
    /// 
    /// The following usage example will catch a swapped path: <br/>
    /// <code>
    /// var validatedPath = Validate(path, ValidationFlags.IsFile | ValidationFlags.IsNotReserved);
    /// using ValidatedHandleResult validatedResult = ValidatePathHandle(validatedPath);
    /// </code> <br/>
    /// 
    /// </remarks>
    /// <param name="validated">The <see cref="PathValidationResult"/> from an earlier call to <see cref="Validate"/>.</param>
    /// <param name="access">The access requested on the handle, if not provided, defaults to read.</param>
    /// <returns>A <see cref="ValidatedHandleResult"/>, whose <c>Handle</c> is only set if every check passed.</returns>
    /// <exception cref="ArgumentException"/>
    public static ValidatedHandleResult ValidatePathHandle(PathValidationResult validated, FileAccess access = FileAccess.Read)
    {
        ArgumentNullException.ThrowIfNull(validated);
        ThrowIfAccessIsInvalid(access);

        if (!validated.IsValid) { return new ValidatedHandleResult(validated, Handle: null); }

        // Handling edge cases where a PathIdentity could not be determined for a given path.
        if (validated.FullPath is null || validated.Identity.FullPath != validated.FullPath) {
            return FailedValidationResult(
                validated.Requested, 
                validated.Identified, 
                validated.FullPath, 
                FailureReasons.NoIdentity
            );
        }

        return ValidatePathHandleCore(
            validated.FullPath, 
            validated.Requested, 
            access, 
            previousIdentity: validated.Identity
        );
    }

    # pragma warning disable CS0419
    /// <summary> The logic shared by both overloads of <see cref="ValidatePathHandle"/>. </summary>
    /// <param name="path">The path to use for determination, and to open.</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to compare against the provided path.</param>
    /// <param name="access">The <see cref="FileAccess"/> requested on the opened <see cref="SafeFileHandle"/>.</param>
    /// <param name="rejectSubAndSuperscriptChars">Whether or not subscript and superscript chars should be rejected outright.</param>
    /// <param name="previousIdentity">The <see cref="PathIdentity"/> returned by an earlier call to <see cref="Validate"/>, if there was one.</param>
    /// <param name="beforeOpen">
    /// An <see cref="Action"/> that runs between classification and opening. <br/> 
    /// This is used in Xunit tests to prevent regressions in hardening support.
    /// </param>
    internal static ValidatedHandleResult ValidatePathHandleCore(
        string path, 
        ValidationFlags requested, 
        FileAccess access = FileAccess.Read, 
        bool rejectSubAndSuperscriptChars = false,
        PathIdentity? previousIdentity = null,
        Action<string>? beforeOpen = null
    )
    {
        ThrowIfAccessIsInvalid(access);
        RunPreValidationChecks(path, requested, rejectSubAndSuperscriptChars);

        TryGetFullPath(path, out string? fullPath);

        // File systems on Linux only reserve an Inode value while the associated path exists.
        // Once the file at a given path is moved, the Inode value is often immediately reassigned to the next file created in the file system.
        
        // To properly account for this:
        // The handle is preserved (pinned) prior to classification, and is held until all comparison operations have completed.

        // This eliminates the risk of a TOCTOU race condition on Linux machines.

        var pinError = 0;

        // Only pinning on Linux.
        using var pinnedHandle = OperatingSystem.IsLinux() && fullPath is not null ? 
            PreservePathInode(fullPath!, out pinError) : 
            null;
        
        var identified = Identify(path, fullPath, out var identity);

        var reason = identity.FailureReason ?? Evaluate(requested, identified);

        if (reason is not null) { 
            return FailedValidationResult(requested, identified, fullPath, reason); 
        }
        
        if (fullPath is null) { 
            return FailedValidationResult(requested, identified, fullPath: null, FailureReasons.Unresolvable); 
        }
        
        if (!identity.Exists) { 
            return FailedValidationResult(requested, identified, fullPath, FailureReasons.DoesNotExist); 
        }

        if (identity.IsSymlink || identity.FileType != UnixFileType.RegularFile)
        {
            var found = identity.IsSymlink
                ? (identity.SymlinkParent is not null
                    ? $"a symlinked parent ({identity.SymlinkParent})"
                    : "a symlink")
                : identity.FileType.ToString();

            var failureReason = $"only regular files can be opened, found {found}";
                
            return FailedValidationResult(requested, identified, fullPath, failureReason);
        }

        if (previousIdentity is { } previous && !IsSameFile(previous, identity)) {
            return FailedValidationResult(requested, identified, fullPath, FailureReasons.ChangedSinceValidated);
        }

        if (pinError != 0) { 
            return FailedValidationResult(requested, identified, fullPath, FailureReasons.FromErrno(pinError)); 
        }

        if (OperatingSystem.IsLinux() && !PinMatches(pinnedHandle, identity)) {
            return FailedValidationResult(requested, identified, fullPath, FailureReasons.ChangedSinceValidated);
        }

        // For certain file systems, such as FAT32, Windows provides no Volume Serial Number or Inode.
        // In such cases, the file's handle cannot be validated.
        if (OperatingSystem.IsWindows() && (identity.Ino == 0 || identity.Dev == 0)) {
            return FailedValidationResult(requested, identified, fullPath, FailureReasons.NoFileId);
        }

        // Invoking an Xunit test action, if provided.
        beforeOpen?.Invoke(fullPath);

        SafeFileHandle? handle = null;

        var keepHandle = false;

        try
        {
            var assignmentResult = AssignHandle(fullPath, requested, identified, out handle, access);
            
            if (assignmentResult is not null) { return assignmentResult; }
            
            if (!SafeFileHandleMatchesFullPath(handle, fullPath, identity))
            {
                handle?.Dispose();
                return FailedValidationResult(
                    requested, 
                    identified, 
                    fullPath, 
                    FailureReasons.ChangedAtOpen
                );
            }

            keepHandle = true;

            var validationResult = new PathValidationResult(
                IsValid: true, 
                requested, 
                identified, 
                fullPath, 
                FailureReason: null
            ) { Identity = identity };

            return new ValidatedHandleResult(validationResult, handle);
        }

        #if DEBUG
        
        catch (Exception ex) when (ex is 
            IOException or 
            UnauthorizedAccessException or 
            PlatformNotSupportedException or 
            TypeLoadException
        )
        {
            Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(ValidatePathHandle)}(\"{path}\")");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
        
            handle?.Dispose();
            return FailedValidationResult(requested, identified, fullPath, $"the file could not be opened ({ex.GetType().Name})");
        }

        #else 

        catch (Exception ex) when (ex is 
            IOException or 
            UnauthorizedAccessException or 
            PlatformNotSupportedException or 
            TypeLoadException
        )
        {
            handle?.Dispose();
            return FailedValidationResult(requested, identified, fullPath, $"the file could not be opened ({ex.GetType().Name})");
        }

        #endif


        finally
        {
            // Preventing a mem leak on Windows hosts.
            if (!keepHandle) { handle?.Dispose(); }
        }
    }

    /// <summary> 
    /// Throws an <see cref="ArgumentException"/> if <paramref name="access"/> is not a valid member of <see cref="FileAccess"/>.
    /// </summary>
    /// <exception cref="ArgumentException"/>
    private static void ThrowIfAccessIsInvalid(FileAccess access)
    {
        if (access is not (FileAccess.Read or FileAccess.Write or FileAccess.ReadWrite)) {
            throw new ArgumentOutOfRangeException(
                nameof(access), 
                access, 
                "access must be FileAccess.Read, FileAccess.Write or FileAccess.ReadWrite."
            );
        }
    }

    /// <summary> Whether two <see cref="PathIdentity"/>'s point to the same file entry. </summary>
    /// <remarks>Checks for the same Device/Inode values and creation times. </remarks>
    private static bool IsSameFile(PathIdentity first, PathIdentity second) =>
        first.Exists && second.Exists &&
        first.Dev == second.Dev && first.Ino == second.Ino && first.CreationTime == second.CreationTime;

    /// <summary> Preserves the Inode associated with <paramref name="fullPath"/> without opening its content. </summary>
    /// <remarks> This operation does not require any permissions. </remarks>
    /// <param name="fullPath">The path whose Inode will be preserved, without a symlink to a final target being followed.</param>
    /// <param name="error">Zero on success, otherwise the error number returned by the kernel.</param>
    [SupportedOSPlatform("linux")]
    private static SafeFileHandle? PreservePathInode(string fullPath, out int error)
    {
        var flags = O_PATH | O_NOFOLLOW | O_CLOEXEC;
        var pin = OpenAtNativeUnix(AT_FDCWD, fullPath, flags);
        error = pin.IsInvalid ? DisposeHandleAndReturnError(pin) : 0;

        return error == 0 ? pin : null;
    }

    /// <summary> Whether <paramref name="pinnedHandle"/> points to the same file as <see cref="PathIdentity.FullPath"/>. </summary>
    /// <remarks> Ensures: <br/>
    /// <list type="bullet">
    /// <item><paramref name="pinnedHandle"/> is not a null value. </item>
    /// <item>A call to <see cref="FStatManaged"/> using <paramref name="pinnedHandle"/> returned a zero exit code. </item>
    /// <item>The outputted <see cref="Stat"/> from <see cref="FStatManaged"/> has matching Device and Inode values. </item>
    /// </list>
    /// </remarks>  
    [SupportedOSPlatform("linux")]
    private static bool PinMatches(SafeFileHandle? pinnedHandle, PathIdentity identity) =>
        pinnedHandle is not null &&
        FStatManaged(pinnedHandle, out var st) == 0 &&
        st.st_dev == identity.Dev && 
        st.st_ino == identity.Ino;

    /// <summary> Runs the shared pre-validation checks for <see cref="Validate"/> and <see cref="ValidatePathHandleCore"/>. </summary>
    /// <remarks> An exception is thrown if one of the pre-validation checks are failed. </remarks>
    /// <param name="path">The path to use for determination</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to match against the provided path.</param>
    /// <param name="rejectSubAndSuperscriptChars">Whether or not subscript characters should be rejected outright, with no exceptions.</param>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="InvalidCastException"/>
    /// <exception cref="PathTooLongException"/>
    internal static void RunPreValidationChecks(string path, ValidationFlags requested, bool rejectSubAndSuperscriptChars)
    {
        ArgumentNullException.ThrowIfNull(path);

        // Null path characters result in truncation during marshalling for lstat(2) / statx(2).
        // Therefore, a path containing a null char is to be rejected.
        if (path.Contains('\0')) { 
            throw new ArgumentException("The provided path contains a null character."); 
        }

        if (PathIsEmptyOrTooLong(path, out var exception)) {
            throw exception!;
        } 
        
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (WindowsPathHasRejectedChars(path, rejectSubAndSuperscriptChars)) { 
            throw new ArgumentException("The provided path contains invalid subscript character(s)"); 
        }

        // Ensuring invalid bits cast as ValidationFlag(s) are rejected.
        if (RequestedFlagsAreInvalid(requested)) {
            throw new InvalidCastException("An invalid value was cast as a ValidationFlags.");
        }
    }

    /// <summary> Attempts to assigns <paramref name="handle"/> using <paramref name="fullPath"/>. </summary>
    /// <remarks> Workflow: <br/>
    /// <list type="bullet">
    /// <item> <b>Windows 10/11</b>: Calls <see cref="TryOpenHandleNoFollow"/> which doesnt follow a symlink in the final path. </item>
    /// <item> <b>macOS 12+</b>: Calls <see cref="OpenAtManaged(string, int?, out SafeFileHandle)"/> using <see cref="O_NOFOLLOW_ANY"/>. </item>
    /// <item> <b>FreeBSD 12+</b>: Calls <see cref="OpenAtManaged(string, FileAccess, out SafeFileHandle)"/> using <paramref name="access"/>. </item>
    /// <item> <b>Linux 5.6+</b>: Calls <see cref="OpenAt2Managed"/> using <c><see cref="RESOLVE_NO_SYMLINKS"/></c>. </item>
    /// <item> <b>Linux 5.5 and older</b>: Calls <see cref="OpenAtManaged(string, FileAccess, out SafeFileHandle)"/> using <paramref name="access"/>. </item>
    /// </list>
    /// </remarks>
    /// <param name="fullPath">The path to use for determination, and to open.</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to compare against the provided path.</param>
    /// <param name="identified">The <c>ValidationFlags</c> that apply to the provided <paramref name="fullPath"/></param>
    /// <param name="handle">The handle resolved from the provided path, or null if an error occurs.</param>
    /// <param name="access">The access requested on the handle, if not provided, defaults to read.</param>
    /// <returns>A <see cref="ValidatedHandleResult"/> if <paramref name="handle"/> couldn't be assigned to, otherwise null.</returns>
    private static ValidatedHandleResult? AssignHandle(
        string fullPath, 
        ValidationFlags requested, 
        ValidationFlags identified,
        out SafeFileHandle? handle,
        FileAccess access = FileAccess.Read
    )
    {
        // Windows 10/11
        if (OperatingSystem.IsWindowsVersionAtLeast(10)) {
            var errorNumber = OpenForAccessWindows(fullPath, access, out handle);

            if (errorNumber != 0) {
                var reason = FailureReasons.FromWindowsError(errorNumber);
                return FailedValidationResult(requested, identified, fullPath, reason);
            }
        } 

        // macOS 12+
        else if (OperatingSystem.IsMacOSVersionAtLeast(12))
        {
            var openPath = fullPath;

            // O_NOFOLLOW_ANY will cause openat(2) to reject any path that contains symlink:
            var flags = (GetUnixOpenFlags(access) & ~O_NOFOLLOW) | O_NOFOLLOW_ANY;
            var errorNumber = OpenAtManaged(openPath, flags, out handle);

            if (errorNumber != 0) {
                var reason = FailureReasons.FromErrno(errorNumber);
                return FailedValidationResult(requested, identified, fullPath, reason);
            }
        }

        // Linux 5.6+.
        else if (IsModernLinuxKernel)
        {
            var how = new OpenHow() {
                flags = (ulong)GetUnixOpenFlags(access),
                resolve = RESOLVE_NO_SYMLINKS
            };

            #pragma warning disable CA1416 // Validate platform compatibility
            
            var errorNumber = OpenAt2Managed(fullPath, ref how, out handle);
            
            #pragma warning restore CA1416 // Validate platform compatibility

            // If for some reason openat2(2) is unavailable via syscall on Linux 5.6+ then
            // Library.OpenAtManagedByWalking is used as a runtime safe fallback.
            // If openat2(2) is ran in a containerized sandbox it may be blocked with EPERM being returned instead of ENOSYS.
            // If the file is inaccessible or reserved, OpenAtManagedByWalking will catch such a case.
            if (errorNumber == ENOSYS || errorNumber == EPERM) {
                #pragma warning disable CA1416 // Validate platform compatibility
                
                errorNumber = OpenAtManagedByWalking(fullPath, access, out handle);

                #pragma warning restore CA1416 // Validate platform compatibility
            }

            if (errorNumber != 0) {
                var reason = FailureReasons.FromErrno(errorNumber);
                return FailedValidationResult(requested, identified, fullPath, reason);
            }    
        }

        // FreeBSD or Linux 5.5 and older
        else 
        {

            #pragma warning disable CA1416 // Validate platform compatibility
            
            var errorNumber = OpenAtManagedByWalking(fullPath, access, out handle);
            
            #pragma warning restore CA1416 // Validate platform compatibility

            if (errorNumber != 0) {
                var reason = FailureReasons.FromErrno(errorNumber);
                return FailedValidationResult(requested, identified, fullPath, reason);
            }
        }

        return null;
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
    /// Returns <c>true</c> if: The <paramref name="handle"/>'s volume serial number and file ID match <paramref name="identity"/>, 
    /// and its final path matches <paramref name="fullPath"/>.
    /// <br/><br/>
    /// <b>Unix-like:</b><br/>
    /// Returns <c>true</c> if:<br/>
    /// <list type="bullet">
    /// <item>The managed fstat call exits with a 0 status code. </item>
    /// <item>The returned mode is verifiably <see cref="S_IFREG"/>. </item>
    /// <item>The marshalled stat struct's dev and ino bits match the provided PathIdentity's values. </item>
    /// <item>On macOS and FreeBSD, the <see cref="PathIdentity.CreationTime"/> time matches too. </item>
    /// </list>otherwise <c>false</c>
    /// </summary>
    /// <remarks>
    /// <b>Unix-Like:</b> The <paramref name="handle"/> must be a <see cref="UnixFileType.RegularFile"/> 
    /// with the same Dev and Ino values as <paramref name="identity"/>. <br/>
    /// <b>Windows:</b> The file ID must match, and the final path of the <paramref name="handle"/> must resolve to <paramref name="fullPath"/>.
    /// This is checked using <see cref="TryGetSafeFileHandleFinalPathWindows"/> and <see cref="TryGetFullWindowsPath"/> respectively. <br/><br/>
    /// <b>Notes:</b> 
    /// <list type="bullet"> 
    /// <item>Mapped network drives and substituted drives on Windows resolve to a different final path, so they will return <c>false</c>.</item>
    /// <item><b>Reference:</b> https://ss64.com/nt/subst.html</item>
    /// </list>
    /// </remarks>
    /// <param name="handle">The <c>SafeFileHandle</c> that was just opened by <see cref="ValidatePathHandleCore"/>.</param>
    /// <param name="fullPath">The absolute path that was opened by <see cref="ValidatePathHandleCore"/>.</param>
    /// <param name="identity">The <see cref="PathIdentity"/> resolved before calling <see cref="ValidatePathHandleCore"/>.</param>
    internal static bool SafeFileHandleMatchesFullPath(SafeFileHandle? handle, string fullPath, PathIdentity identity)
    {
        if (handle is null) { return false; }

        // Checks that a newly opened handle's final path matches "fullPath".
        if (OperatingSystem.IsWindows())
        {
            // If Ino is 0, then no identity was provided by Windows for the path.
            if (identity.Ino == 0 || identity.Dev == 0) { return false; }

            var hasHandle = TryGetHandleInfoWindows(handle, out var handleInfo);

            var isInvalidHandle = !hasHandle || 
                                  handleInfo.Identifier != identity.Ino || 
                                  handleInfo.VolumeSerialNumber != identity.Dev;

            if (isInvalidHandle) { return false; }

            // The final path check still rejects linked parents, mapped drives and subst drives.
            try
            {
                var finalPath = TryGetSafeFileHandleFinalPathWindows(handle);
                var expectedPath = TryGetFullWindowsPath(fullPath);

                return finalPath is not null && 
                       expectedPath is not null && 
                       string.Equals(finalPath, expectedPath, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return false; }
        }

        // Checks:
        // The managed fstat call exits with a 0 status code.
        // The returned mode is verifiably S_IFREG
        // The marshalled stat struct's dev and ino bits match the provided PathIdentity's values.
        // The st_birthtime returned from the fstat(2) call matches the one put forth by the created identity.
        return FStatManaged(handle, out var st) == 0
            && ToUnixFileType(st.st_mode) == UnixFileType.RegularFile
            && st.st_dev == identity.Dev
            && st.st_ino == identity.Ino
            && CreationTimeMatches(st, identity);
    }

    /// <summary> Determines if the provided <see cref="Stat"/>'s <c>st_birthtime</c> matches <see cref="PathIdentity.CreationTime"/>. </summary>
    /// <remarks> 
    /// This function will always return true on Linux machines as <see cref="PreservePathInode(string, out int)"/> handles pinning. <br/>
    /// Additionally in a containerized/sandboxed environment (such as Docker or Firecracker), opening an overlayfs file will change this creation time.
    /// </remarks>
    private static bool CreationTimeMatches(Stat st, PathIdentity identity) =>
        OperatingSystem.IsLinux() || 
        identity.CreationTime == 0 || 
        st.st_birthtime == identity.CreationTime;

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


    # region OpenAtManaged constants and helper functions

        # region File Status Flags
        
            /// <summary> Read-only permissions. </summary>
            /// <remarks> References: <br/>
            /// <list type="bullet">
            /// <item> <b>FreeBSD 12+</b>:  https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n72</item>
            /// <item> <b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L98 </item>
            /// <item> 
            /// <b>Linux (glibc 2.28+)</b>: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/O_RDONLY 
            /// </item>
            /// <item> 
            /// <b>Linux (glibc 2.28+)</b>: https://github.com/lsds/musl/blob/master/include/fcntl.h#L43 
            /// </item>
            /// </list>
            /// </remarks>
            internal const int O_RDONLY = 0x0;
            
            /// <summary> Write-only permissions. </summary>
            /// <remarks> References: <br/>
            /// <list type="bullet">
            /// <item> <b>FreeBSD 12+</b>:  https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n73</item>
            /// <item> <b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L99 </item>
            /// <item> 
            /// <b>Linux (glibc 2.28+)</b>: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/O_WRONLY 
            /// </item>
            /// <item> 
            /// <b>Linux (glibc 2.28+)</b>: https://github.com/lsds/musl/blob/master/include/fcntl.h#L44 
            /// </item>
            /// </list>
            /// </remarks>
            internal const int O_WRONLY = 0x1;

            /// <summary> Read and Write permissions. </summary>
            /// <remarks> References: <br/>
            /// <list type="bullet">
            /// <item> <b>FreeBSD 12+</b>:  https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n74</item>
            /// <item> <b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L100 </item>
            /// <item> 
            /// <b>Linux (glibc 2.28+)</b>: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/O_RDWR 
            /// </item>
            /// <item> 
            /// <b>Linux (glibc 2.28+)</b>: https://github.com/lsds/musl/blob/master/include/fcntl.h#L45 
            /// </item>
            /// </list>
            /// </remarks>
            internal const int O_RDWR = 0x2;
        
        # endregion 

        # region File Open Flags

            /// <summary>
            /// The caller is requesting a non-blocking open file operation; this is used to prevent named pipes from call blocking.
            /// </summary>
            /// <remarks>References: <br/>
            /// <list type="bullet">
            /// <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n89</item>
            /// <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L115</item>
            /// <item><b>Linux (glibc)</b>: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/O_NONBLOCK</item>
            /// <item><b>Linux (musl)</b>:
            ///     <list type="bullet">
            ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L6</item>
            ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L6</item>
            ///     </list>
            /// </item>
            /// </list>
            /// </remarks>
            internal static int O_NONBLOCK => OperatingSystem.IsLinux() ? 0x800 : 0x4;

            /// <summary> Set close_on_exec. </summary>
            /// <remarks>References: <br/>
            /// <list type="bullet">
            /// <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n130</item>
            /// <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L165</item>
            /// <item><b>Linux (glibc)</b>: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/__O_CLOEXEC</item>
            /// <item><b>Linux (musl)</b>:
            ///     <list type="bullet">
            ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L12</item>
            ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L12</item>
            ///     </list>
            /// </item>
            /// </list>
            /// </remarks>
            internal static int O_CLOEXEC => 
                OperatingSystem.IsLinux() ? 0x80000 : 
                OperatingSystem.IsMacOS() ? 0x1000000 : 
                OperatingSystem.IsFreeBSD() ? 0x100000 :
                throw new PlatformNotSupportedException("O_CLOEXEC is only defined on Linux, macOS, and FreeBSD.");

            /// <summary> Do not follow links. </summary>
            /// <remarks>References: <br/>
            /// <list type="bullet">
            ///     <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n99</item>
            ///     <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L125</item>
            /// </list>
            /// <b>Linux (glibc)</b>: <br/>
            /// <list type="bullet">
            ///     <item>X64: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/__O_NOFOLLOW</item>
            ///     <item>ARM64: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/aarch64/bits/fcntl.h.html#25</item>
            /// </list>
            /// <b>Linux (musl)</b>:
            /// <list type="bullet">
            ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L11</item>
            ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L11</item>
            /// </list>
            /// </remarks>
            internal static int O_NOFOLLOW => 
                !OperatingSystem.IsLinux() ? 0x100 : 
                RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 0x8000 : 
                0x20000;

            /// <summary> prevent the OS from assigning the opened file as the process's controlling terminal when opening a TTY device file. </summary>
            /// <remarks>References: <br/>
            /// <list type="bullet">
            /// <item><b>FreeBSD 12+</b>: https://cgit.freebsd.org/src/tree/sys/sys/fcntl.h#n109</item>
            /// <item><b>macOS 12+</b>: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L145</item>
            /// <item><b>Linux (glibc)</b>:
            ///     <list type="bullet">
            ///     <item>X64: https://codebrowser.dev/glibc/glibc/sysdeps/unix/sysv/linux/bits/fcntl-linux.h.html#_M/O_NOCTTY</item>
            ///     <item>ARM64: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/fcntl.h#L33</item>
            ///     </list>
            /// </item>
            /// <item><b>Linux (musl)</b>:
            ///     <list type="bullet">
            ///     <item>X64: https://github.com/ifduyue/musl/blob/master/arch/generic/bits/fcntl.h#L3</item>
            ///     <item>ARM64: https://github.com/ifduyue/musl/blob/master/arch/aarch64/bits/fcntl.h#L3</item>
            ///     </list>
            /// </item>
            /// </list>
            /// </remarks>
            internal static int O_NOCTTY => 
                OperatingSystem.IsLinux() ? 0x100 : // octal 0400
                OperatingSystem.IsFreeBSD() ? 0x8000 : // octal 100000
                OperatingSystem.IsMacOS() ? 0x00020000 : // octal 400000
                throw new PlatformNotSupportedException("O_NOCTTY is only defined on Linux, macOS, and FreeBSD.");
                

            /// <summary> no symlinks allowed in path. (macOS only) </summary>
            /// <remarks> Reference: https://github.com/apple/darwin-xnu/blob/main/bsd/sys/fcntl.h#L176 </remarks>
            internal static int O_NOFOLLOW_ANY => 0x20000000;

            /// <summary> matches the behavior of macOS' <see cref="O_NOFOLLOW_ANY"/> extension, but for Linux 5.6+ using openat2(2). </summary> 
            /// <remarks> Reference: https://github.com/torvalds/linux/blob/master/include/uapi/linux/openat2.h#L37 </remarks>
            internal static ulong RESOLVE_NO_SYMLINKS => 0x04;

        #endregion

        # region Helper Functions

            /// <summary>
            /// Maps the provided <paramref name="access"/> to the appropriate (g)libc/musl header value. 
            /// </summary>
            /// <param name="access">The requested <see cref="FileAccess"/> to use for determination.</param>
            /// <returns>A <c>Int32</c> representing the associated (g)libc/musl header value. </returns>
            /// <exception cref="ArgumentOutOfRangeException"></exception>
            private static int GetUnixOpenFlags(FileAccess access)
            {
                var accessMode = access switch
                {
                    FileAccess.Read => O_RDONLY,
                    FileAccess.Write => O_WRONLY,
                    FileAccess.ReadWrite => O_RDWR,
                    _ => throw new ArgumentOutOfRangeException(nameof(access))
                };

                return accessMode | O_NONBLOCK | O_NOFOLLOW | O_CLOEXEC | O_NOCTTY;
            }

        #endregion

    #endregion
        
    # region Managed Calls to Unix Native Functions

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
                Console.WriteLine($"Failed to resolve {nameof(CurrentLayout)} for {RuntimeInformation.OSDescription}");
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
                        mask: STATX_MASK | STATX_BTIME,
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

        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException) { return StatUnavailable; }

        #if DEBUG
        catch (Exception ex)
        {
            Console.WriteLine($"[DEBUG]: An exception occured on a call to {nativeCall}");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
            
            return -1;
        }

        #else

        catch { return -1; }

        #endif
            

        finally
        {
            if (referenced) { 
                handle.DangerousRelease(); 
            }
        }


    }


    /// <summary>
    /// A managed wrapper around <c>openat(2)</c> on Unix-like and Linux machines.
    /// </summary>
    /// <param name="fullPath">The path to use for the call to <c>openat(2)</c></param>
    /// <param name="access">A <see cref="FileAccess"/> member for the desired permission(s). </param>
    /// <param name="handle">A non negative integer (UInt32) representing the file handle (descriptor) that was opened with this call, if successful, otherwise an error number returned from the kernel.</param>
    /// <returns>Zero for a successful call, or a non-zero exit code representing a system error constant. </returns>
    [UnsupportedOSPlatform("windows")]
    internal static int OpenAtManaged(string fullPath, FileAccess access, out SafeFileHandle handle)
    {
        handle = OpenAtNativeUnix(
            fd: AT_FDCWD, 
            path: fullPath,
            oflag: GetUnixOpenFlags(access)
        );

        if (handle.IsInvalid) {
            return DisposeHandleAndReturnError(handle);
        }

        return 0;
    }

    /// <summary>
    /// A managed wrapper around <c>openat(2)</c> on Unix-like and Linux machines.
    /// </summary>
    /// <remarks>If <paramref name="oflag"/> is not provided, the following value is assigned: 
    /// <list type="bullet">
    /// <item><b>Linux/FreeBSD</b>: <see cref="O_NOFOLLOW"/></item> 
    /// <item><b>macOS</b>: <see cref="O_NOFOLLOW_ANY"/></item>
    /// </list>
    /// </remarks>  
    /// <param name="fullPath">The path to use for the call to <c>openat(2)</c></param>
    /// <param name="oflag">
    /// An <c>Int32</c> representing a native open flag as defined by the current host platform. </param>
    /// <param name="handle">A non negative integer (UInt32) representing the file handle (descriptor) that was opened with this call, if successful, otherwise an error number returned from the kernel.</param>
    /// <returns>Zero for a successful call, or a non-zero exit code representing a system error constant. </returns>
    [UnsupportedOSPlatform("windows")]
    internal static int OpenAtManaged(string fullPath, int? oflag, out SafeFileHandle handle)
    {
        oflag ??= 
            OperatingSystem.IsMacOS() ? O_NOFOLLOW_ANY : 
            (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD()) ? O_NOFOLLOW :

            throw new PlatformNotSupportedException(
                $"openat(2) is only defined on Linux, macOS, and FreeBSD, the current host is {RuntimeInformation.OSDescription}."
            );
            
        handle = OpenAtNativeUnix(
            fd: AT_FDCWD, 
            path: fullPath,
            (int)oflag
        );

        if (handle.IsInvalid) {
            return DisposeHandleAndReturnError(handle);
        }

        return 0;
    }

    /// <summary> A managed wrapper around <c>openat2(2)</c> on Linux machines, both Glibc and Musl. </summary>
    /// <param name="fullPath">The path to use for the call to <c>openat2(2)</c></param>
    /// <param name="how">A <see cref="OpenHow"/>  should open the target path</param>
    /// <param name="handle">The opened handle, or null if an error occurred.</param>
    /// <returns>Zero for a successful call, or a non-zero code representing the error number returned by the kernel.</returns>
    [SupportedOSPlatform("linux")]
    internal static unsafe int OpenAt2Managed(string fullPath, ref OpenHow how, out SafeFileHandle? handle)
    {
        handle = default;

        long fileDescriptor;

        do 
        {
            fileDescriptor = SysCallNative(
                number: __NR_openat2,
                dirfd: AT_FDCWD,
                pathname: fullPath,
                ref how,
                size: (nuint)sizeof(OpenHow)
            );
        } 
        
        while (fileDescriptor < 0 && Marshal.GetLastPInvokeError() == EINTR);

        if (fileDescriptor < 0)
        {
            int errorNumber = Marshal.GetLastPInvokeError();
            return errorNumber == 0 ? -1 : errorNumber;
        }

        handle = new SafeFileHandle((nint)fileDescriptor, ownsHandle: true);
        return 0;
    }

    # endregion

    # region Managed Calls to Windows Native Functions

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
        
        #if DEBUG
        
        catch (Exception ex)
        {
            Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(TryGetSafeFileHandleFinalPathWindows)}");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
            return null;
        }
        
        #else
        
        catch { return null; }
        
        #endif
    }

    /// <summary>
    /// A managed call to the native <c>GetLongPathNameW</c> function from the Windows kernel.
    /// </summary>
    /// <remarks>
    /// The returned length can exceed MAX_PATH when the caller sets <c>ignoreStandardMaxPathLimit</c> to <c>true</c> in <see cref="TryGetFullWindowsPath"/>. <br/>
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getlongpathnamew
    /// </remarks>
    /// <param name="path">The path whose resolved length is to be determined. <br/>
    /// By default, the name is limited to MAX_PATH characters. <br/>
    /// To extend this limit to 32,767 wide characters, prepend <c>"\\?\"</c> to the path. 
    /// </param>
    /// <param name="buffer">A buffer to which the resolved path will be written; resized if needed.</param>
    /// <returns>The number of TCHARS written to <paramref name="buffer"/>, excluding the null terminator.</returns>
    [SupportedOSPlatform("windows")]
    internal static uint GetWindowsLongPathLength(string path, ref char[] buffer)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(buffer);

        unsafe
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                fixed (char* pBuffer = buffer)
                {
                    uint result = GetLongPathNameWNativeWindows(path, pBuffer, (uint)buffer.Length);
                    if (result == 0)
                    {
                        throw new Win32Exception(Marshal.GetLastPInvokeError());
                    }

                    // result >= buffer.Length means buffer was too small and result includes the null terminator.
                    if (result >= buffer.Length)
                    {
                        buffer = new char[result];
                        continue;
                    }

                    return result;
                }
            }

            throw new InvalidOperationException("Failed to resolve the long path within the retry limit.");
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
    /// <exception cref="InvalidOperationException"/>
    /// <exception cref="InvalidOperationException"/>
    /// <exception cref="PlatformNotSupportedException"/>
    [SupportedOSPlatform("windows")]
    internal static string? TryGetFullWindowsPath(string path, bool ignoreStandardMaxPathLimit = false)
    {
        if (string.IsNullOrEmpty(path)) {
            return null;
        }

        if (!ignoreStandardMaxPathLimit && path.Length > 260)
        {
            throw new InvalidOperationException("Windows file paths may not be more than 260 characters.");
        }

        string sanitizedPath = path;
        
        var isUnescapedLongPath = 
            ignoreStandardMaxPathLimit && 
            path.Length > 260 && 
            !path.StartsWith(@"\\?\", StringComparison.Ordinal);

        // GetWindowsLongPathLength requires "\\?\" to be prepended to any path greater than 260 TCHARs in length.
        if (isUnescapedLongPath)
        {
            sanitizedPath = 
                path.StartsWith(@"\\", StringComparison.Ordinal)
                ? @"\\?\UNC\" + path[2..]
                : @"\\?\" + path;
        }

        char[] buffer = new char[ignoreStandardMaxPathLimit ? 32767 : 260];
        uint length;

        try {
            length = GetWindowsLongPathLength(sanitizedPath, ref buffer);
        }

        #if DEBUG
        
        catch (Exception ex)
        {
            Console.WriteLine($"[DEBUG]: An exception occurred on a call to {nameof(TryGetFullWindowsPath)}(\"{path}\")");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
            return null;
        }

        # else 
        catch { return null; }

        #endif
            

        if (length == 0 || (!ignoreStandardMaxPathLimit && length > 260))
        {
            throw new ArgumentException(
                string.Join(Environment.NewLine, [
                    "The length of the resolved path is invalid.",
                    $"Expected a valid length between 1 and {(ignoreStandardMaxPathLimit ? 32767 : 260)}, received: {length}."
                ]));
        }

        if (ignoreStandardMaxPathLimit && length > 32767)
        {
            throw new ArgumentException($"The resolved path length ({length}) exceeds the maximum supported length of 32767.");
        }

        return SanitizeFinalPathWindows(new string(buffer, 0, (int)length));
    }

    # endregion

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

    # region Native Unix Function Declarations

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
    /// <param name="fd"> The file descriptor (handle) associated with the file to fstat. </param>
    /// <param name="buffer"> The returned <see cref="Stat"/> struct buffer. </param>
    [LibraryImport("libc", EntryPoint = "fstat", SetLastError = true)]
    private static partial int FStatNativeOtherUnix(int fd, [In, Out] byte[] buffer);

    /// <summary> A native <c>fstat(2)</c> call on macOS x64 (Intel) machines. </summary>
    /// <remarks>The inclusion of <b>"$INODE64"</b> in the <c>EntryPoint</c> ensures that <b>_DARWIN_FEATURE_64_BIT_INODE</b> is defined. <br/>
    /// Reference: https://man.freebsd.org/cgi/man.cgi?query=stat&amp;apropos=0&amp;sektion=2&amp;manpath=macOS+26.7&amp;format=html#:~:text=%2F%2A%20when%20%5FDARWIN%5FFEATURE%5F64%5FBIT%5FINODE%20is%20defined%20%2A%2F
    /// </remarks>
    /// <param name="fd"> The file descriptor (handle) associated with the file to fstat. </param>
    /// <param name="buffer"> The returned <see cref="Stat"/> struct buffer. </param>
    [LibraryImport("libc", EntryPoint = "fstat$INODE64", SetLastError = true)]
    private static partial int FStatNativeIntelMac(int fd, [In, Out] byte[] buffer);

    /// <summary> 
    /// A native openat(2) call for:
    /// <list type="bullet">
    /// <item><b>macOS</b> 12+ <b>[X64/ARM64]</b> (Intel/Silicon)</item>
    /// <item><b>FreeBSD</b> 12+ <b>[X64/ARM64]</b></item>
    /// <item><b>Linux</b> 2.6.16+ (glibc 2.4+) <b>[ARM64]</b></item> 
    /// </list>
    /// </summary>
    /// 
    /// <param name="fd"> The file descriptor (handle) associated with path. </param>
    /// <param name="path">The path to open with openat(2)</param>
    /// 
    /// <param name="oflag"> An <c>Int32</c> representing a native open flag as defined by the current host platform. </param>
    /// <remarks>
    /// <list type="bullet">
    /// <item>macOS 12.7: https://man.freebsd.org/cgi/man.cgi?query=openat%26apropos=0%26sektion=2%26manpath=macOS+12.7%26format=html</item>
    /// 
    /// <item>macOS 26.7: https://man.freebsd.org/cgi/man.cgi?query=openat%26apropos=0%26sektion=2%26manpath=macOS+26.7%26format=html</item>
    /// 
    /// <item>FreeBSD 12.0: https://man.freebsd.org/cgi/man.cgi?query=openat%26apropos=0%26sektion=2%26manpath=FreeBSD+12.0-RELEASE%26format=html</item>
    /// 
    /// <item>FreeBSD 15.2-Stable: https://man.freebsd.org/cgi/man.cgi?query=openat%26apropos=0%26sektion=2%26manpath=FreeBSD+15.2-STABLE%26format=html</item>
    /// </list>
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "openat", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial SafeFileHandle OpenAtNativeUnixOnce(int fd, string path, int oflag);

    /// <summary> Calls <see cref="OpenAtNativeUnixOnce"/>, recursively until the return code of openat(2) is not <see cref="EINTR"/>. </summary>
    private static SafeFileHandle OpenAtNativeUnix(int fd, string path, int oflag)
    {
        while (true)
        {
            var handle = OpenAtNativeUnixOnce(fd, path, oflag);

            if (!handle.IsInvalid || Marshal.GetLastPInvokeError() != EINTR) { return handle; }

            handle.Dispose();
        }
    }



    /// <summary>
    /// A native <c>openat2</c> for Linux 5.6+ (<b>glibc 2.10+</b>/<b>musl 1.2.2+</b>)
    /// </summary>
    internal static partial class OpenAt2Native
    {
        /// <summary> A native <c>syscall(2)</c> call to <c>openat2(2)</c> for Linux 5.6+ (<b>glibc 2.10+</b>/<b>musl 1.2.2+</b>) </summary>
        /// <param name="number">The number associated with the openat2(2) syscall on glibc/musl; this will always be 437.</param>
        /// <param name="dirfd">Always defined as <see cref="AT_FDCWD"/>.</param>
        /// <param name="pathname">The path to use for determination.</param>
        /// <param name="how">A <see cref="OpenHow"/> struct that specifies how path should be opened. </param>
        /// <param name="size">The size of the <see cref="OpenHow"/> struct that is being passed to the syscall.</param>
        /// <remarks> Reference: https://www.man7.org/linux/man-pages/man2/syscall.2.html </remarks>
        [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial long SysCallNative(long number, int dirfd, string pathname, ref OpenHow how, nuint size);

        /// <summary> Glibc/Musl don't expose <c>openat2(2)</c>, so <c>syscall(2)</c> is required to invoke it. </summary> 
        /// <remarks> This is shared across Glibc/Musl. <br/>
        /// References: 
        /// <list type="bullet">
        /// <item> <b>Glibc</b>: https://github.com/torvalds/linux/blob/master/include/uapi/asm-generic/unistd.h#L783 </item>
        /// <item> <b>Musl</b>: https://github.com/ifduyue/musl/blob/master/arch/x86_64/bits/syscall.h.in#L351 </item>
        /// </list>
        /// </remarks>
        internal const long __NR_openat2 = 437;


        /// <summary> Specifies how a pathname should be opened. </summary>
        /// <remarks> Reference: https://www.man7.org/linux/man-pages/man2/open_how.2type.html </remarks>
        [StructLayout(LayoutKind.Sequential)]
        public struct OpenHow
        {
            /// <summary> The File open flags (O_*) to use. </summary>
            /// <remarks> A <c>UInt64</c> at offsets <c>0 to 7</c> </remarks>
            public ulong flags;

            /// <summary> The mode for the new file; this will always be 0 as O_CREAT and O_TMPFILE are unused. </summary>
            /// <remarks> A <c>UInt64</c> at offsets <c>8 to 15</c> </remarks>
            public ulong mode;


            /// <summary> The resolution manner flags (RESOLVE_*) to use. </summary>
            /// <remarks> A <c>UInt64</c> at offsets <c>16 to 23</c> </remarks>
            public ulong resolve;
        }

        
    }


    # endregion


}