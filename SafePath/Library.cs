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

using System.Collections.Frozen;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using static SafePath.NativeError;

namespace SafePath;

/// <summary>
/// A lightweight cross-platform library for path classification and validation on Windows, macOS, Linux, and FreeBSD.
/// </summary>
/// <remarks>
/// Extension functionality is bundled with <see cref="Library"/>.
/// <para>This logic exists at:</para>
/// <list type="termdef">
///     <item>
///         <term><b>SafePath/Library.Traverse.Unix.cs</b></term>
///         <description>Unix specific path classification and validation logic.</description>
///     </item>
///     <item>
///         <term><b>SafePath/Library.ValidateHandle.cs</b></term>
///         <description>
///             Cross-platform handle validation logic to ensure the file associated with the provided path was not swapped. <br/>
///             
///             <list type="termdef">
///                 <item>
///                     <term><b>Windows</b></term>
///                     <description>Uses <see cref="FileIdInfo.Identifier"/>.</description>
///                 </item>
///                 <item>
///                     <term><b>Unix/Linux: </b></term>
///                     <description>Uses <see cref="Stat.st_ino"/>.</description>
///                 </item>
///             </list>
///         
///         </description>
///     </item>
///     <item>
///         <term><b>SafePath/Library.Windows</b></term>
///         <description>
///             Windows-specific hardening of <b><see cref="File.OpenHandle"/></b>. <br/> <br/> 
/// 
///             This exposes <b><see cref="TryOpenHandleNoFollow"/></b> whose syntax functionality matches the following Unix/Linux functions:
///             <list type="bullet">
///                 <item><b><see cref="OpenAtManaged(string, int?, out Microsoft.Win32.SafeHandles.SafeFileHandle)"/></b></item>
///                 <item><b><see cref="OpenAtManaged(string, FileAccess, out Microsoft.Win32.SafeHandles.SafeFileHandle)"/></b></item>
///             </list>
///         </description>
///     </item>
///     <item>
///         <term><b>SafePath/Library.WSL</b></term>
///         <description>
///             WSL specific detection and validation logic.<br/>
///             <list type="bullet">
///             <item>This exposes <b><see cref="IsReservedWslPath"/></b> which is called by <b><see cref="IsReservedUnixPath"/></b>.</item>
///             </list>
///         </description>
///     </item>
/// </list>
/// <para>This design decision was put forth prior to the release of v1.0.0.0-rc1.
/// </para>
/// </remarks>

public static partial class Library
{   

    # region Private/Internal Static Fields 

    /// <summary> The root of the drive for the installation of the current host OS. </summary>
    /// <remarks> 
    /// <list type="bullet"> 
    /// <item><b>Windows:</b> (i.e: <c>C:\</c>)</item>
    /// <item><b>Unix-like:</b> <c>/</c>.</item>
    /// </list>
    /// </remarks>
    private static readonly Lazy<string> _systemRootPath = new(() => 
    { 
        if (OperatingSystem.IsWindows()) 
        {
            var folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var pathRoot = Path.GetPathRoot(folderPath);

            if (pathRoot is null || pathRoot.Length == 0) {
                throw new InvalidOperationException("Unable to determine the drive that Windows is installed on.");
            }

            return pathRoot;
        }
        else if (OperatingSystem.IsFreeBSD() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) {
            return new string(Path.DirectorySeparatorChar, 1);
        }

        throw new PlatformNotSupportedException(
            $"SafePath only supports Windows, macOS, Linux, and FreeBSD, your current host is {RuntimeInformation.OSDescription}.");
    });

    /// <summary> The lazily instantiated string value from <see cref="_systemRootPath"/>. </summary>
    internal static string SystemRootPath => _systemRootPath.Value;


    [SupportedOSPlatform("windows")]
    private static readonly Lazy<string> _windowsBootDriveLetter = new(() =>
    {
        var root = SystemRootPath;
        if (string.IsNullOrEmpty(root) || root.Length < 2) {
            throw new InvalidOperationException(
                $"Unable to determine the Windows boot drive letter from '{root}'."
            );
        }

        return root[..1].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, ':');
    });

    [SupportedOSPlatform("windows")]
    internal static string WindowsBootDriveLetter => _windowsBootDriveLetter.Value;

    /// <summary> Paths reserved across both Unix-like and Linux hosts. </summary>
    private static readonly string[] CommonUnixReservedPaths =
    [
        "/dev", "/proc", "/var/run", "/etc", "/bin", "/sbin", "/lib", "/root",
        "/var/lib", "/usr", "/usr/bin", "/usr/sbin", "/usr/lib", "/usr/local/bin",
    ];

    /// <summary> Paths reserved on Linux hosts. </summary>
    private static readonly string[] LinuxReservedPaths =
    [
        "/sys", "/run", "/boot", "/boot/efi",
        "/lib32", "/lib64", "/libx32",
        "/usr/lib32", "/usr/lib64", "/usr/libx32",
        "/libexec",
    ];

    /// <summary> Paths reserved on FreeBSD hosts. </summary>
    private static readonly string[] FreeBsdReservedPaths =
    [
        "/boot", "/libexec", "/usr/lib32", "/compat", "/rescue",
    ];

    /// <summary> Paths reserved on macOS hosts. </summary>
    private static readonly string[] MacOsReservedPaths =
    [
        "/System", "/Library", "/Applications", "/Volumes", "/cores",

        // A unique quirk of the Darwin kernel, is that "/etc", "/var", and "/tmp" are symlinks to "/private".
        // In SafePath v0.1.0.0-prerelease:
        // These symlinks would be incorrectly classified as reserved directories, despite "/private" itself not being reserved.
        // This had an unintended consequence on ScratchSpace.CreateFile(), which lead to the created file sharing this misclassification.
        //
        // As of SafePath v1.0.0.0-rc1, "/var/folders/*" and "/private/tmp" are correctly identified with ValidationFlags.IsNotReserved
        "/private/etc", "/private/var/run", "/private/var/db", "/private/var/root", "/private/var/vm", "/private/var/lib",
        "/var/db", "/var/root", "/var/vm",
    ];

    /// <summary> Reserved unix paths for the current host (determined at runtime). </summary>
    /// <remarks> On Windows, and unrecognized linux distros, this will be an empty array. </remarks>
    private static readonly string[] UnixReservedPaths = GetUnixReservedPaths();

    /// <summary> Builds an array of paths that are reserved by any Unix/Linux host. </summary>
    /// <returns> The array of paths that was built, this will be empty on Windows or unrecognized hosts. </returns>
    private static string[] GetUnixReservedPaths() => true switch
    {
        _ when OperatingSystem.IsLinux()   => [.. CommonUnixReservedPaths, .. LinuxReservedPaths],
        _ when OperatingSystem.IsMacOS()   => [.. CommonUnixReservedPaths, .. MacOsReservedPaths],
        _ when OperatingSystem.IsFreeBSD() => [.. CommonUnixReservedPaths, .. FreeBsdReservedPaths],
        _ => []
    };

    /// <summary> The characters rejected when <c>rejectSubAndSuperscriptChars</c> is set to <c>true</c>. </summary>
    [SupportedOSPlatform("windows")]
    private static readonly char[] SubscriptAndSuperscriptChars = [
        // SubscriptDigits
        '₀', // U+2080
        '₁', // U+2081
        '₂', // U+2082
        '₃', // U+2083
        '₄', // U+2084
        '₅', // U+2085
        '₆', // U+2086
        '₇', // U+2087
        '₈', // U+2088
        '₉', // U+2089

        // SuperscriptDigits
        '⁰', // U+2070
        '¹', // U+00B9
        '²', // U+00B2
        '³', // U+00B3
        '⁴', // U+2074
        '⁵', // U+2075
        '⁶', // U+2076
        '⁷', // U+2077
        '⁸', // U+2078
        '⁹', // U+2079

        // SubscriptLetters
        'ₐ', // U+2090
        'ₑ', // U+2091
        'ₕ', // U+2095
        'ᵢ', // U+1D62
        'ⱼ', // U+2C7C
        'ₖ', // U+2096
        'ₗ', // U+2097
        'ₘ', // U+2098
        'ₙ', // U+2099
        'ₒ', // U+2092
        'ₚ', // U+209A
        'ᵣ', // U+1D63
        'ₛ', // U+209B
        'ₜ', // U+209C
        'ᵤ', // U+1D64
        'ᵥ', // U+1D65
        'ₓ', // U+2093
        'ᵦ', // U+1D66
        'ᵧ', // U+1D67
        'ᵨ', // U+1D68
        'ᵩ', // U+1D69
        'ᵪ', // U+1D6A

        // SubsetSymbols
        '⊂', // U+2282 (Subset Of)
        '⊃', // U+2283 (Superset Of)
        '⊄', // U+2284 (Not A Subset Of)
        '⊅', // U+2285 (Not A Superset Of)
        '⊆', // U+2286 (Subset Of Or Equal To)
        '⊇', // U+2287 (Superset Of Or Equal To)
        '⊊', // U+228A (Subset Of With Not Equal To)
        '⊋', // U+228B (Superset Of With Not Equal To)
    ];

    
    /// <summary> Covers the system directories on the Windows boot drive. </summary>
    [SupportedOSPlatform("windows")]
    private static readonly Lazy<string[]> _windowsReservedPaths = new(() =>
    [
        WindowsInstallationDirectory, 
        $"{WindowsInstallationDirectory}::$INDEX_ALLOCATION",
        TryGetSpecialFolder(Environment.SpecialFolder.ProgramFiles, "Program Files"), 
        TryGetSpecialFolder(Environment.SpecialFolder.ProgramFilesX86, "Program Files (x86)"), 
        TryGetSpecialFolder(Environment.SpecialFolder.CommonApplicationData, "ProgramData"),
        $"{SystemRootPath}System Volume Information", 
        $"{SystemRootPath}$Recycle.Bin", 
        $"{SystemRootPath}Recovery",
        @$"\\localhost\{WindowsBootDriveLetter}$\Windows"
    ]);

    /// <summary> The directory that Windows is installed in. </summary>
    [SupportedOSPlatform("windows")]
    private static string WindowsInstallationDirectory => TryGetSpecialFolder(Environment.SpecialFolder.Windows, "Windows");

    /// <summary> Attempts to resolve the provided <paramref name="folder"/>. </summary>
    /// <remarks> 
    /// If the resolution fails (an empty string is returned), <paramref name="default"/> is appended to <see cref="SystemRootPath"/>.
    /// </remarks>
    [SupportedOSPlatform("windows")]
    private static string TryGetSpecialFolder(Environment.SpecialFolder folder, string @default) =>
        Environment.GetFolderPath(folder) is { Length: > 0 } path ? 
            path : 
            Path.Combine(SystemRootPath, @default);


    [SupportedOSPlatform("windows")]
    internal static string[] WindowsReservedPaths => _windowsReservedPaths.Value;

    /// <summary> While most of these are not used directly by any modern versions of Windows, they are used indirectly via DOS compatibility layers. </summary>
    [SupportedOSPlatform("windows")]
    internal static readonly HashSet<string> WindowsReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase) 
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM¹", "COM²", "COM³", "LPT¹", "LPT²", "LPT³",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary> A collection of supported conditional pairings, built from the members of <c>ValidationFlags</c>.</summary>
    internal static readonly Condition[] Conditions = [
        new(ValidationFlags.IsBlockDevice, ValidationFlags.IsNotBlockDevice, "a block device", [OSPlatform.Windows]),
        new(ValidationFlags.IsDirectory, ValidationFlags.IsNotDirectory, "a directory", []),
        new(ValidationFlags.IsFile, ValidationFlags.IsNotFile, "a file", []),
        new(ValidationFlags.IsPipe, ValidationFlags.IsNotPipe, "a named pipe (fifo)", [OSPlatform.Windows]),
        new(ValidationFlags.IsSymlink, ValidationFlags.IsNotSymlink, "a symlink", []),
        new(ValidationFlags.IsSocket, ValidationFlags.IsNotSocket, "socket", [OSPlatform.Windows]),
        new(ValidationFlags.IsReserved, ValidationFlags.IsNotReserved, "reserved path", [])
    ];

    /// <summary> Whether or not the current platform is a Unix-like machine. </summary>
    internal static readonly bool IsUnixLike = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD();

    /// <summary> 
    /// Used in <see cref="LStatManaged"/> to determine if the entry point needs <c>"$INODE64"</c> to avoid usage of the legacy 32-bit <c>"ino_t"</c> layout. 
    /// </summary>
    /// <remarks>
    /// This legacy struct was first deprecated way back in 2014 back in Mac OS X 10.9.1.
    /// 
    /// It still remains in the modern Darwin kernel for backwards compatibility with older versions of OSX.<br/>
    /// 
    /// Reference: https://manpagez.com/man/2/lstat/#:~:text=An%20lstat()%20function%20call%20appeared%20in%204.2BSD.
    /// </remarks>
    internal static bool IsIntelMac => OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.X64;

    #endregion

    # region Public API

    /// <summary> Flags used for validating path input. </summary>
    /// <remarks> Negative flags (IsNot*)  are defined first to avoid collision with their positive counterparts (Is*). </remarks>
    [Flags]
    public enum ValidationFlags : short
    {
        /// <summary> No flags were requested or identified. </summary>
        None = 0,

        /// <summary> Checks if the path doesn't represent a block device. </summary>
        /// <remarks> Checks !IsBlockDevice </remarks>
        IsNotBlockDevice = 1,

        /// <summary> Checks if the path doesn't represent a directory. </summary>
        /// <remarks> Checks <code>!IsDirectory</code> </remarks>
        IsNotDirectory = 2,

        /// <summary> Checks if the path doesn't represent a file. </summary>
        /// <remarks> Checks <code>!IsFile</code> </remarks>
        IsNotFile = 4,

        /// <summary> Checks if the path doesn't represent a pipe (fifo). </summary>
        /// <remarks> Checks <code>!IsPipe</code> </remarks>
        IsNotPipe = 8,

        /// <summary> Checks if the path doesn't represent a symlink. </summary>
        /// <remarks> Checks <code>!IsSymlink</code> </remarks>
        IsNotSymlink = 16,

        /// <summary> Checks if the path doesn't represent a Unix socket. </summary>
        /// <remarks> Checks <code>!IsSocket</code> </remarks>
        IsNotSocket = 32,

        /// <summary> Checks if the path is not reserved by one of the 4 supported OS. </summary>
        /// <remarks> Checks <code>!IsReserved</code> </remarks>
        IsNotReserved = 64,

        /// <summary> Checks if the path represents a Unix block device. </summary>
        /// <remarks> Absolute path starts with <c>/dev/*</c> on Unix-like systems, or
        /// <list type="bullet">
        /// <item>/dev/sdX - SATA, SAS, and USB storage.</item>
        /// <item>/dev/nvme0nX - NVMe storage.</item>
        /// <item>/dev/vda - a virtual disk on a KVM or cloud guest.</item>
        /// <item>/dev/mmcblk0 - an SD card or eMMC device.</item>
        /// </list>
        /// </remarks>
        IsBlockDevice = 128,

        /// <summary> Checks if the path represents a directory. </summary>
        /// <remarks> Uses LStat(2), and <code>Directory.Exists()</code> if the path is a symlink.</remarks>
        IsDirectory = 256,

        /// <summary> Checks if the path represents a file. </summary>
        /// <remarks> Uses LStat(2), and <code>File.Exists()</code> if the path is a symlink.</remarks>
        IsFile = 512,

        /// <summary> Checks if the path represents a named pipe (fifo). </summary>
        IsPipe = 1024,

        /// <summary> Checks if the path represents a symlink. </summary>
        /// <remarks> Uses LStat(2) on Unix-like/Linux machines, or the NTFS reparse point attribute on Windows.</remarks>
        IsSymlink = 2048,

        /// <summary> Checks if the path represents a Unix socket. </summary>
        IsSocket = 4096,

        /// <summary> Checks if the path is reserved by one of the 4 supported OS. </summary>
        /// <remarks> Uses IsBlockDevice and an extensive list of known root directories that are reserved for OS operations. </remarks>
        IsReserved = 8192,
        
    }

    /// <summary> The result of a call to <see cref="Validate"/> which represents a past snapshot of the provided path. </summary>
    /// <remarks>
    /// <b>Notes:</b>
    /// <list type="bullet">
    /// <item> To prevent a TOCTOU race condition, please avoid accessing a path just because <paramref name="IsValid"/> is <c>true</c>. </item>
    /// <item> Because a <see cref="PathValidationResult"/> is a past snapshot, by the time the handle is accessed, its contents may have been modified. </item> 
    /// <item> 
    /// Pass this to <see cref="ValidatePathHandle(PathValidationResult, FileAccess)"/> and 
    /// check <see cref="ValidatedHandleResult.Handle"/> is not null before accessing it. 
    /// </item>
    /// <item> Usage Example: <see href="https://github.com/Static-Codes/SafePath/blob/main/README.md#validatepathhandle"/> . </item>
    /// </list>
    /// </remarks>
    /// <param name="IsValid">true if the path is valid, otherwise false.</param>
    /// <param name="Requested">
    /// A collection of requested <see cref="ValidationFlags"/> seperated by the bitwise OR op <c>'|'</c>
    /// </param>
    /// <param name="Identified">
    /// A collection of identified <see cref="ValidationFlags"/> computed by <see cref="Identify"/> </param>
    /// <param name="FullPath">The absolute path on disk that was resolved using the provided path, or <c>null</c>.</param>
    /// <param name="FailureReason">A nullable string dictating the reason for failure.</param>
    public sealed record PathValidationResult(
        bool IsValid, 
        ValidationFlags Requested,
        ValidationFlags Identified, 
        string? FullPath, 
        string? FailureReason
    )
    {
        /// <summary> 
        /// The past representation of <see cref="FullPath"/>, which is used to calls to:
        ///     <list type="bullet"> 
        ///         <item><see cref="ValidatePathHandle(PathValidationResult, FileAccess)"/>.</item> 
        ///         <item><see cref="ValidatePathHandle(string, ValidationFlags, FileAccess, bool)"/>.</item> 
        ///     </list>
        /// </summary>
        internal PathIdentity Identity { get; init; }

        /// <summary> Compares all members of a <see cref="PathValidationResult"/> excluding <see cref="Identity"/>. </summary>
        /// <remarks> Since <see cref="PathValidationResult"/> is untrusted, it's not compared as it's validity has yet to be determined. </remarks>   
        /// <param name="result"> The <see cref="PathValidationResult"/> to perform a comparison against. </param>
        public bool Equals(PathValidationResult? result) =>
            result is not null &&
            IsValid == result.IsValid &&
            Requested == result.Requested &&
            Identified == result.Identified &&
            FullPath == result.FullPath &&
            FailureReason == result.FailureReason;

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(IsValid, Requested, Identified, FullPath, FailureReason);
    }

    /// <summary> Validates that the provided path matches the identity put forth by the requested <c>ValidationFlags</c>. </summary>
    /// <remarks>
    /// <b>Notes:</b>
    /// <list type="bullet">
    /// <item> 
    /// To prevent a TOCTOU race condition, please avoid accessing a path just because <see cref="PathValidationResult.IsValid"/> is <c>true</c>. 
    /// </item>
    /// <item> 
    /// Because a <see cref="PathValidationResult"/> is a past snapshot, by the time the handle is accessed, its contents may have been modified. 
    /// </item> 
    /// <item> 
    /// Pass this to <see cref="ValidatePathHandle(PathValidationResult, FileAccess)"/> and 
    /// check <see cref="ValidatedHandleResult.Handle"/> is not null before accessing it. 
    /// </item>
    /// <item> Usage Example: <see href="https://github.com/Static-Codes/SafePath/blob/main/README.md#validatepathhandle"/> . </item>
    /// </list>
    /// </remarks>
    /// <param name="path">The path to use for determination</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to match against the provided path.</param>
    /// <param name="rejectSubAndSuperscriptChars">
    /// Whether or not subscript and superscript chars should be rejected outright, with no exceptions; defaults to <c>false</c>.
    /// </param>
    /// <returns>A <see cref="PathValidationResult"/> record containing data collected during the determination process.</returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="InvalidCastException"/>
    /// <exception cref="PathTooLongException"/>
    public static PathValidationResult Validate(string path, ValidationFlags requested, bool rejectSubAndSuperscriptChars = false)
    {
        RunPreValidationChecks(path, requested, rejectSubAndSuperscriptChars);

        TryGetFullPath(path, out string? fullPath);

        var identified = Identify(path, fullPath, out var result);
        
        // In SafePath v0.1.0.0-prerelease:
        // - A failed evaluation behaved identical to an evaluation that did not identify any flags.
        //
        // In further unit testing:
        // - A negative ValidationFlags (IsNot*) returned UnixFileType.Unknown where UnixFileType.None was expected.
        // 
        // As of SafePath v1.0.0.0-rc1 this has been corrected.
        var failureString = result.FailureReason ?? Evaluate(requested, identified);

        return new PathValidationResult(
            IsValid: failureString is null, 
            requested, 
            identified, 
            fullPath, 
            failureString
        ) { Identity = result };
    }

    /// <summary> A collection of the 2187 (3^7) validation combinations of <see cref="ValidationFlags"/>. </summary>
    /// <remarks> <b>Notes:</b> <br/>
    /// <list type="bullet">
    /// <item> Each combination contains 3 options, (<c>None</c>, <c>Is*</c>, and <c>IsNot*</c>). </item>
    /// <item> Contradicting flags are therefore not supported, i.e: <c>ValidationFlags.IsFile | ValidationFlags.IsNotFile</c>. </item>
    /// </list>
    /// </remarks>
    private static readonly FrozenSet<ValidationFlags> SupportedFlagCombos = GetSupportedFlagCombos().ToFrozenSet();

    /// <summary> Builds the collection used by <see cref="SupportedFlagCombos"/> </summary>
    private static IEnumerable<ValidationFlags> GetSupportedFlagCombos()
    {
        int endingPos = 1;
        for (int pos = 0; pos < Conditions.Length; pos++) { endingPos *= 3; }

        for (int pos = 0; pos < endingPos; pos++)
        {
            var flags = ValidationFlags.None;
            int currentPos = pos;

            for (int i = 0; i < Conditions.Length; i++)
            {
                // Appending each flag based on the current pos within the iteration of Conditions.
                flags |= (currentPos % 3) switch 
                {
                    1 => Conditions[i].Positive, // Is*
                    2 => Conditions[i].Negative, // IsNot*
                    _ => ValidationFlags.None,   // None
                };

                currentPos /= 3;
            }

            yield return flags;
        }
    }

    /// <summary> Determines whether or not the provided path represents a symbolic link to another path on disk. </summary>
    /// <remarks> Notes:
    /// <list type="bullet"> 
    /// <item>This does not guarantee a file will exist at the path specified by the symlink</item>
    /// <item>SafePath is lexical in nature, such that input can be validated before it is written to disk.</item>
    /// </list>
    /// </remarks>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c>If the path represents a symbolic link to another path on disk, otherwise <c>false</c></returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    public static bool IsSymlink(string path)
    {
        ThrowIfPathIsInvalid(path);

        if (!TryGetFullPath(path, out var fullPath)) { throw new IOException(FailureReasons.Unresolvable); }

        // Recursively reads the path starting from its root and walking downing until the last segment is reached.
        var identity = ValidateParentsOfIdentity(GetPathIdentity(fullPath!));

        if (identity.FailureReason is null) { return identity.IsSymlink; }

        throw identity.ErrorCode is { } errorCode ? 
            ToException(errorCode, fullPath!) : 
            new IOException(identity.FailureReason);
    }

    /// <summary> Checks whether or not the provided path is a named pipe (FIFO) </summary>
    /// <param name="path">The path to use for determination</param>
    /// <returns><c>true</c> if the provided path is a named pipe (FIFO), otherwise <c>false</c></returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    public static bool IsPipe(string path) {
        ThrowIfPathIsInvalid(path);

        return GetUnixFileType(path) == UnixFileType.Fifo;
    }

    /// <summary> Checks whether or not the provided path is a Unix socket. </summary>
    /// <param name="path">The path to use for determination</param>
    /// <returns><c>true</c> if the provided path is a Unix socket, otherwise <c>false</c></returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    public static bool IsSocket(string path) { 
        
        ThrowIfPathIsInvalid(path);

        return GetUnixFileType(path) == UnixFileType.DomainSocket;
    }


    /// <summary> Checks whether or not the provided path is a Unix block device. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c> if the provided path is a Unix block device, otherwise <c>false</c></returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    public static bool IsBlockDevice(string path)
    {
        ThrowIfPathIsInvalid(path);

        // This generic catchall for '/dev/*' adds a behavior change that is not present in any other Is* function.
        // If a path starts with '/dev/' then it's rejected to prevent overwriting device files.
        if (Path.GetFullPath(path).StartsWith("/dev/", StringComparison.Ordinal)) { return true; }

        return GetUnixFileType(path) == UnixFileType.BlockDevice;
    }

    /// <summary> Checks whether or not the provided path is a reserved system path for the <c>current</c>host operating system. </summary>
    /// <remarks> 
    /// <b>Windows:</b><br/>
    /// <list type="bullet">
    /// <item>
    /// Checks if the path contains a Windows Device Namespace represented by a sequence of escape chars. 
    /// </item>
    /// <item>
    /// Checks if the path contains a directory or file name that is reserved by Windows.
    /// </item>
    /// <item>
    /// Checks if the path is a Windows system directory on current machine's boot drive.
    /// </item> <br/><br/>
    /// <b>Unix-Like</b> <br/>
    /// <item> Checks if the path is a Unix system directory.</item>
    /// </list><br/><br/>
    /// <b>Notes</b>: 
    /// <list type="bullet"/> 
    /// <item>Unlike <see cref="Validate"/>, this function doesn't open any handles, it only evaluates the path's text.</item>
    /// <item>In this function, a symlink to a target inside <c>/etc/</c> returns <c>false</c>.</item>
    /// <item>To properly evaluate symlinks, please call <see cref="Validate"/> which returns <see cref="ValidationFlags.IsReserved"/> </item>
    /// </remarks>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c> if the provided path is a reserved system path, otherwise <c>false</c></returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    public static bool IsReservedPath(string path)
    {
        ThrowIfPathIsInvalid(path);

        // Ensuring an unresolvable path doesn't get marked as safe for the caller.
        if (!TryGetFullPath(path, out var fullPath)) { throw new IOException(FailureReasons.Unresolvable); }

        return IsReservedFullPath(fullPath!, knownBlockDevice: null);
    }

    /// <summary> The core logic behind <see cref="IsReservedPath"/>. </summary>
    /// <remarks> This function should only be called once a path has already been resolved. </remarks>
    /// <param name="fullPath">The absolute path returned by <c>Path.GetFullPath()</c>.</param>
    /// <param name="knownBlockDevice">Whether the path is a block device, or <c>null</c> to look it up.</param>
    internal static bool IsReservedFullPath(string fullPath, bool? knownBlockDevice)
    {
        if (OperatingSystem.IsWindows())
        {
            // Ensuring device namespaces cannot be provided, which if misused can lock up or even break a windows installation; per:
            // https://www.howtogeek.com/windows-cannot-name-a-folder-con/#:~:text=Can%20I%20bypass
            if (IsWindowsDeviceNamespace(fullPath)) { return true; }

            // Rejecting the various windows device paths. 
            if (HasWindowsReservedDeviceName(fullPath)) { return true; }

            // Rejecting paths matching the system directories from the root of the current Windows installation.
            // An attempt is made to dynamically resolve the active  
            if (IsReservedWindowsPath(fullPath, StringComparison.OrdinalIgnoreCase)) { return true; }
        }

        else if (IsUnixLike)
        {
            // macOS paths are not case sensitive, so "/private/ETC" opens "/private/etc".
            var comparison = OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (IsReservedUnixPath(fullPath, comparison)) { return true; }

            // If a device is known to be a block device, then disk access via IsBlockDevice is not necessary.
            if (knownBlockDevice ?? IsBlockDevice(fullPath)) { return true; }
        }
        else {
            throw new PlatformNotSupportedException(
                "The current device is not supported by SafePath, however, it has managed to bypass the runtime platform check"
            );
        }

        return false;
    }

    # endregion

    # region Internal Library Utilities

    /// <summary> The shared logic for every public API member with a single <paramref name="path"/> parameter. </summary>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    internal static void ThrowIfPathIsInvalid(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Null path characters result in truncation during marshalling for lstat(2) / statx(2).
        if (path.Contains('\0')) { throw new ArgumentException("The provided path contains a null character.", nameof(path)); }

        if (PathIsEmptyOrTooLong(path, out var exception)) { throw exception!; }
    }

    /// <summary> Represents data used for determination in <see cref="Evaluate"/>  </summary>
    /// <param name="Positive">The flag representing a positive match for this condition.</param>
    /// <param name="Negative">The flag representing a negative match for this condition.</param>
    /// <param name="Name">A short identifier for the current condition.</param>
    /// <param name="UnsupportedPlatforms">The platforms that do not support this condition </param>
    internal sealed record Condition(
        ValidationFlags Positive, ValidationFlags Negative, string Name, OSPlatform[] UnsupportedPlatforms
    );

    /// <summary> Represents the result of a call to <see cref="Identify"/>. </summary>
    /// <param name="FullPath">A nullable string representing either the absolute path resolved by TryGetFullPath(), or <c>null</c>.</param>
    /// <param name="Exists"><c>true</c> if the path exists, otherwise <c>false</c>.</param>
    /// <param name="FileType">The UnixFileType resolved from the provided path. Note: symlinks are never followed.</param>
    /// <param name="IsDirectory"><c>true</c> if the path is a directory, otherwise <c>false</c>.</param>
    /// <param name="IsSymlink"><c>true</c> if the path is a symlink, or an NTFS reparse point on Windows, otherwise <c>false</c>.</param>
    /// <param name="Dev">
    /// On Unix-like/Linux, <see cref="Stat.st_dev"/>. <br/>
    /// On Windows, <see cref="FileIdInfo.VolumeSerialNumber"/>.
    /// </param>
    /// <param name="Ino">
    /// On Unix-like/Linux, <see cref="Stat.st_ino"/>. <br/>
    /// On Windows, <see cref="FileIdInfo.Identifier"/>.
    /// </param>
    /// <param name="FailureReason">A nullable string dictating the reason for failure.</param>
    /// <param name="SymlinkParent">The parent symlink that caused <paramref name="IsSymlink"/> to be set to true. </param>
    /// <param name="CreationTime"> 
    /// Stores the Unix Epoch Time the file was created. <br/>
    /// This is used to differentiate two paths that were provided the same inode number. <br/>
    /// Defaults to <c>0</c> until required for a comparison.
    /// </param>
    /// <param name="ErrorCode"> The underlying <see cref="int"/> associated with <paramref name="FailureReason"/>, if present. </param>
    internal readonly record struct PathIdentity(
        string? FullPath,
        bool Exists,
        UnixFileType FileType,
        bool IsDirectory,
        bool IsSymlink,
        UInt128 Dev,
        UInt128 Ino,
        string? FailureReason,
        string? SymlinkParent = null,
        Int128 CreationTime = default,
        int? ErrorCode = null
    );

    /// <summary> Identifies the positive (Is*) <c>ValidationFlags</c> that pertain to the provided path. </summary>
    /// <remarks> This does not handle the negative <c>ValidationFlags</c>, those are handled by <see cref="Validate"/>. </remarks>
    /// <param name="rawPath">An unsanitized path that will be used to initialize <paramref name="fullPath"/>, if it's not provided.</param>
    /// <param name="fullPath">The absolute path resolved by Path.GetFullPath(), this must be set of <paramref name="rawPath"/> is not.</param>
    /// <param name="result">A <see cref="PathIdentity"/> object returned by a call to <see cref="Identify"/>.</param>
    /// <returns>A collection of <c>ValidationFlags</c> that pertain to the provided path. </returns>
    /// <exception cref="PathTooLongException"/>
    internal static ValidationFlags Identify(string? rawPath, string? fullPath, out PathIdentity result)
    {
        if (string.IsNullOrEmpty(rawPath) && string.IsNullOrEmpty(fullPath)) {
            throw new InvalidOperationException($"{nameof(rawPath)} and {nameof(fullPath)} cannot both be null in {nameof(Identify)}()");    
        }

        if (rawPath is not null && PathIsEmptyOrTooLong(rawPath, out var exception)) { throw exception!; }

        ValidationFlags identified = ValidationFlags.None;

        // Instantiates a PathIdentity object using the default value associated with each of the struct member's types.
        result = default;

        bool fullPathPresent = fullPath is not null;

        // If the fullPath was not provided an attempt is made to safely resolve it.
        if (!fullPathPresent) {

            // If fullPath is null, then rawPath is guaranteed to not be null.
            fullPathPresent = TryGetFullPath(rawPath!, out fullPath);

            // If the resolution still fails and/or returns null/whitespace, execution is ended here.
            if (!fullPathPresent || string.IsNullOrWhiteSpace(fullPath)) {
                result = new PathIdentity(
                    FullPath: null,
                    Exists: false, 
                    FileType: UnixFileType.None, 
                    IsDirectory: false, 
                    IsSymlink: false, 
                    Dev: 0, 
                    Ino: 0, 
                    FailureReason: FailureReasons.Unresolvable
                );
                return identified;
            }
        }

        // As of SafePath v1.0.0.0-rc1: 
        // 
        // The result of a single identification call is shared across all checks against members of ValidationFlags
        // 
        // Previously the following occurred:
        // - TOCTOU by instantiating multiple FileInfo objects and then accessing them outside their defined scope.
        // Credit to https://github.com/Windows10CE for the analysis :)

        var identity = GetPathIdentity(fullPath!);

        result = ValidateParentsOfIdentity(identity);

        if (result.FailureReason is not null) { return identified; }

        // A complete blacklist for the Unix system device directory ('/dev/*') is applied. 
        // This is done to prevent overwriting device files, which can lead to unintended consequences, including but not limited to: 
        // - Failed system calls
        // - General system instability
        // - Even a bricked installation.
        //
        // Note: '/DEV/*', '/dEV/*', etc. are reserved but are NOT block devices, so the comparison must be case sensitive.
        bool isBlockDevice = (
            result.FileType == UnixFileType.BlockDevice || 
            (!OperatingSystem.IsWindows() && fullPath!.StartsWith("/dev/", StringComparison.Ordinal))
        );

        bool isDirectory = result.IsDirectory;
        bool isFile = result.FileType == UnixFileType.RegularFile;

        // The following arm matches the correctly implemented behavior put forth in SafePath v0.1.0.0-prerelease.
        // A symlink provides its target's Unix file type. 
        // The target's Unix file type is expressed as a single bit.
        // It should not be confused with UnixFileType, which is represented by a ushort (UInt16).
        // Notes: 
        //  - Both of these are resolved in the same system call.
        //  - Symlinks and hardlinks are followed, ensuring the target is not swapped during the lookup.
        if (!OperatingSystem.IsWindows() && result.FileType == UnixFileType.Symlink) {
            var target = GetTargetFileType(fullPath!);
            isDirectory = target == UnixFileType.Directory;
            isFile = target == UnixFileType.RegularFile;
        }

        // If any of these arms are executed, the previous flag remains applied.
        // This will result in for example `/dev/bin` being resolved as `IsDirectory, IsReserved`
        // If a symlink's target cannot be resolved, then for caller safety it's assumed to be a reserved path.
        bool isReserved = 
            IsReservedFullPath(fullPath!, isBlockDevice) || 
            (result.IsSymlink && (
                ResolveLinks(fullPath!) is not { } realPath || 
                IsReservedFullPath(realPath, isBlockDevice)
            ));

        if (isReserved) { identified |= ValidationFlags.IsReserved; }
        if (isBlockDevice) { identified |= ValidationFlags.IsBlockDevice; }
        if (isDirectory) { identified |= ValidationFlags.IsDirectory; }
        if (isFile) { identified |= ValidationFlags.IsFile; }
        if (result.FileType == UnixFileType.Fifo) { identified |= ValidationFlags.IsPipe; }
        if (result.IsSymlink) { identified |= ValidationFlags.IsSymlink; }
        if (result.FileType == UnixFileType.DomainSocket) { identified |= ValidationFlags.IsSocket; }

        return identified;
    }
    
    /// <summary>
    /// Checks if <paramref name="path"/> is a null/empty string or its length is greater than <see cref="PathLength.Max"/>. 
    /// </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="exception">The exception thrown when <paramref name="path"/> is empty or too long. </param>
    /// <returns><c>true</c> if <paramref name="path"/> is to be rejected, otherwise false, if not.</returns>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="PathTooLongException"/>
    internal static bool PathIsEmptyOrTooLong(string? path, out Exception? exception)
    {
        exception = default;

        try 
        {
            if (string.IsNullOrEmpty(path)) {
                exception = new ArgumentException($"{nameof(path)} cannot be null in a call to {nameof(PathIsEmptyOrTooLong)}()");    
                throw exception;
            }

            // Ensuring the error message will accurately reflect the appropriate path length and unit.
            var (length, unit) = 
                OperatingSystem.IsWindows() ? 
                    (path.Length, "characters") : 
                    (Encoding.UTF8.GetByteCount(path), "bytes");

            if (length >= PathLength.Max) {
                exception = new PathTooLongException(
                    $"The provided path is {length} {unit}, however your OS only supports paths up to {PathLength.Max - 1} (followed by a NUL term)."
                );
                throw exception;
            }
            return false;
        }


        #if DEBUG
        
        catch (Exception ex)
        {
            Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(PathIsEmptyOrTooLong)}(\"{path}\")");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
            return true;
        }

        #else
        
        catch { return true; }
    
        #endif
            
    }

    /// <summary>
    /// Determines whether or not the <paramref name="requested"/> flags are valid. 
    /// </summary>
    /// <param name="requested">The <see cref="ValidationFlags"/> to use for determination.</param>
    /// <returns><c>true</c> if the <paramref name="requested"/> flags are invalid, otherwise <c>false</c></returns>
    internal static bool RequestedFlagsAreInvalid(ValidationFlags requested) => !SupportedFlagCombos.Contains(requested);

    # endregion
    
    # region Private Library Utilities

    /// <summary> Calls <see cref="Identify"/> on the provided path without following a final symlink (if present). </summary>
    /// <remarks>
    /// <b>Windows:</b> Calls <c>File.GetAttributes()</c>. <br/>
    /// <b>Unix-Like:</b> Calls <c>lstat(2)</c>.<br/>
    /// <b>Linux</b>Calls <c>statx(2)</c>
    /// As of SafePath v1.0.0.0-rc1 the following applies:
    /// <list type="bullet">
    ///  
    /// <item> A non-existent path is not treated as an error (represented by -1), however, all other exit codes are. </item> 
    /// <item> Reference objects created during the identification process will be destroyed. </item>
    /// </list>
    /// This result serves as a past snapshot/representation of a provided path. <br/>
    /// Even if the representation is a millisecond in the past, by the time you access the result, the path may have had its contents swapped or even deleted.
    /// </remarks>
    /// <param name="fullPath">The absolute path resolved by Path.GetFullPath()</param>
    /// <returns>A <see cref="PathIdentity"/> object</returns>
    private static PathIdentity GetPathIdentity(string fullPath)
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var handleInfo = GetWindowsPathInfo(fullPath);

                var isDirectory = handleInfo.Attributes.HasFlag(FileAttributes.Directory);
                var type = handleInfo.SpecialType ??
                    (isDirectory ? UnixFileType.Directory : UnixFileType.RegularFile);

                return new PathIdentity(
                    FullPath: fullPath,
                    Exists: true,
                    FileType: type,
                    IsDirectory: isDirectory,
                    IsSymlink: handleInfo.IsSymlink ?? false,
                    Dev: handleInfo.VolumeSerialNumber,
                    Ino: handleInfo.Identifier,
                    FailureReason: null
                );
            }

            // Handling both FileNotFound and DirectoryNotFound exceptions.
            // As outlined in multiple comments above, a non-existent path is not treated as an failure, therefore, it receives no FailureReason.

            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) {
                return new PathIdentity(
                    FullPath: fullPath,
                    Exists: false,
                    FileType: UnixFileType.None,
                    IsDirectory: false, 
                    IsSymlink: false, 
                    Dev: 0, 
                    Ino: 0, 
                    FailureReason: null
                );
            }
            catch (Exception ex) 
            {
                #if DEBUG
                    Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(GetPathIdentity)}(\"{fullPath}\")");
                    Console.WriteLine($"[DEBUG]: Error: {ex}");
                #endif
                
                return new PathIdentity(
                    FullPath: fullPath,
                    Exists: false, 
                    FileType: UnixFileType.None, 
                    IsDirectory: false, 
                    IsSymlink: false, 
                    Dev: 0, 
                    Ino: 0, 
                    FailureReason: $"Failed to query the provided path ({ex.GetType().Name}): {ex.Message}"
                );
            }
        }

        var exitCode = LStatManaged(fullPath, out var st);

        if (exitCode == 0)
        {
            var type = ToUnixFileType(st.st_mode);
            return new PathIdentity(
                FullPath: fullPath,
                Exists: true, 
                FileType: type, 
                IsDirectory: type == UnixFileType.Directory, 
                IsSymlink: type == UnixFileType.Symlink, 
                Dev: st.st_dev, 
                Ino: st.st_ino, 
                FailureReason: null,
                CreationTime: st.st_birthtime
            );
        }

        if (exitCode is ENOENT or ENOTDIR) { 
            return new PathIdentity(
                FullPath: fullPath,
                Exists: false, 
                FileType: UnixFileType.None, 
                IsDirectory: false, 
                IsSymlink: false, 
                Dev: 0, 
                Ino: 0, 
                FailureReason: null
            ); 
        }

        return new PathIdentity(
            FullPath: fullPath,
            Exists: false,
            FileType: UnixFileType.None,
            IsDirectory: false,
            IsSymlink: false,
            Dev: 0,
            Ino: 0,
            FailureReason: $"Failed to query the provided path using lstat(2) / statx(2); Exit code: {exitCode}",
            ErrorCode: exitCode
        );
    }

    /// <summary>
    /// Used by <c>ValidateParentsOfIdentity</c> during recursive walking operations.
    /// </summary>
    /// <param name="parent">The parent directory being evaluated.</param>
    /// <param name="root">The root path of the current machine.</param>
    /// <returns>
    /// <c>true</c> if the parent directory being evaluated is non-null, non-empty, and does NOT equal <paramref name="root"/>, otherwise false. 
    /// </returns>
    private static bool IsValidParent(string? parent, string? root) => !string.IsNullOrEmpty(parent) && !string.Equals(parent, root, StringComparison.Ordinal);

    /// <summary>
    /// If <paramref name="identity"/> is not a symlink and it did not set a <c>FailureReason</c>, its parent(s) are recursively walked and validated.
    /// </summary>
    /// <param name="identity">A <see cref="PathIdentity"/> object returned by calling <see cref="Identify"/>.</param>
    /// <returns></returns>
    private static PathIdentity ValidateParentsOfIdentity(PathIdentity identity)
    {   
        // If identity has a FailureReason or IsSymlink set, identity is returned in an unmodified state.
        if (identity.FailureReason is not null || identity.IsSymlink) { return identity; }

        // The root of the provided fullPath, which is used in calls to IsValidParent(parent, root)
        var root = Path.GetPathRoot(identity.FullPath);
        var parents = new Stack<string>();

        // Recursively checking for parents that were resolved off the provided fullPath.
        // This operation continues until GetDirectoryName() returns null value, at which time ancestors will have been populated.
        for (var parent = Path.GetDirectoryName(identity.FullPath); 
            IsValidParent(parent, root); 
            parent = Path.GetDirectoryName(parent)
        ) { parents.Push(parent!); }

        // Validating the resolved parents are valid paths on disk.
        foreach (var parent in parents)
        {
            var parentIdentity = GetPathIdentity(parent);

            // If the call to GetPathIdentity(parent) fails:
            // The provided identity's FailureReason is overwritten with the caller's FailureReason.
            if (parentIdentity.FailureReason is not null) { 
                return identity with { 
                    FailureReason = parentIdentity.FailureReason, 
                    ErrorCode = parentIdentity.ErrorCode 
                }; 
            }

            // As outlined in the XML Doc comments for IsSymlink:
            // - SafePath does not guarantee the existence of parent directories recursively walked from identify.FullPath
            if (!parentIdentity.Exists) { return identity; }

            if (parentIdentity.IsSymlink) { 
                return identity with { 
                    IsSymlink = true, 
                    SymlinkParent = parent 
                }; 
            }
        }

        return identity;
    }

    /// <summary>
    /// Checks whether or not the provided path has the NTFS Reparse Point attribute.
    /// </summary>
    /// <param name="fullPath">The path to use for determination.</param>
    /// <param name="attributes">The <c>FileAttributes</c> resolved from calling <c>File.GetAttributes(fullPath)</c></param>
    /// <returns><c>true</c> if the path is a link, or is a reparse point that cannot be read, otherwise <c>false</c></returns>
    private static bool IsWindowsReparsePoint(string fullPath, FileAttributes attributes)
    {
        if (!attributes.HasFlag(FileAttributes.ReparsePoint)) { return false; }

        FileSystemInfo? target = null;

        try {
            target = attributes.HasFlag(FileAttributes.Directory)
                ? Directory.ResolveLinkTarget(fullPath, false)
                : File.ResolveLinkTarget(fullPath, false);
        }

        // If the path is known to be a reparse point, and cannot be read, then for caller safety it's assumed to be a link.
        #if DEBUG
        
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to read the target of '{fullPath}', which has the NTFS Reparse Point attribute.");
            Console.WriteLine($"[ERROR]: {ex}");
            return true;
        }
        
        #else

        catch { return true; }
        
        #endif


        return target is not null;
    }

    /// <summary>
    /// Resolves the <c>UnixFileType</c> associated with the provided <paramref name="fullPath"/>
    /// </summary>
    /// <param name="fullPath">The path to use for determination.</param>
    /// <returns>
    /// The <c>UnixFileType</c> associated with the provided path, or <c>UnixFileType.None</c> if its target cannot be read.
    /// </returns>
    private static UnixFileType GetTargetFileType(string fullPath)
    {
        return StatManaged(fullPath, followLinks: true, out var st) == 0 ? 
            ToUnixFileType(st.st_mode) : 
            UnixFileType.None;
    }

    /// <summary>
    /// Performs a platform check for the provided condition, then validates the identified flags contains the requested flags.
    /// </summary>
    /// <param name="requested">A collection of requested <c>ValidationFlags</c></param>
    /// <param name="identified">The <c>ValidationFlags</c> that apply to the provided path.</param>
    /// <param name="condition">The condition whose state will be checked.</param>
    /// <param name="failures">A list of failure messages that occurred.</param>
    private static void CheckConditionState(ValidationFlags requested, ValidationFlags identified, Condition condition, ref List<string> failures)
    {
        bool wantsPositive = HasRequested(requested, condition.Positive);
        bool wantsNegative = HasRequested(requested, condition.Negative);
        bool hasPositive = identified.HasFlag(condition.Positive);

        // Ensuring only ValidationFlags that were requested are checked. 
        // This check was not present in SafePath v0.1.0.0-prerelease.
        // This lead to unintended behavior where every call would fail when a machine did not support a given condition.
        if (!wantsPositive && !wantsNegative) { return; }

        foreach (var unsupportedPlatform in condition.UnsupportedPlatforms)
        {
            var platform = unsupportedPlatform.ToString();
            if (OperatingSystem.IsOSPlatform(platform)) {
                // If a caller is on an unsupported platform, negative ValidationFlags are skipped.
                // This avoids unnecessary runtime checks.
                if (wantsPositive) { 
                    failures.Add($"{condition.Name} not available on {platform}"); 
                }
                return;
            }
        }

        if (wantsPositive && !hasPositive) { 
            failures.Add($"expected {condition.Name}"); 
        }

        else if (wantsNegative && hasPositive) { 
            failures.Add($"expected not {condition.Name}"); 
        }
    }

    /// <summary> Checks the defined Condition objects using the requested and identified flags. </summary>
    /// <param name="requested">The <c>ValidationFlags</c> passed to <c>SafePath.Library.Validate</c></param>
    /// <param name="identified">The <c>ValidationFlags</c> that apply to the provided path.</param>
    /// <returns>A nullable string; Contains error logs if not null.</returns>
    private static string? Evaluate(ValidationFlags requested, ValidationFlags identified)
    {
        List<string> failures = [];

        foreach (var condition in Conditions) {
            CheckConditionState(requested, identified, condition, ref failures);
        }

        return failures.Count == 0 ? null : string.Join(Environment.NewLine, failures);
    }

    /// <summary> Uses a bitwise AND operator to determine if <c>requested</c> has <c>flagToCheck</c> set. </summary>
    /// <param name="requested">A single flag or collection of flags seperated by a bitwise OR operator.</param>
    /// <param name="flagToCheck">A single flag whose existance in <c>requested</c> is checked.</param>
    /// <returns><c>true</c> if <c>requested</c> has <c>flagToCheck</c></returns>
    private static bool HasRequested(ValidationFlags requested, ValidationFlags flagToCheck)
    {
        int reqFlag = (int)requested;
        int ftc = (int)flagToCheck;

        return ftc > (int)ValidationFlags.None && (reqFlag & ftc) == ftc;
    }

    private static bool WindowsPathHasRejectedChars(string path, bool shouldReject) => 
        OperatingSystem.IsWindows() && 
        shouldReject && 
        HasSubscriptChars(path);

    /// <summary> Checks whether or not the provided path is reserved by Windows. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="comparison">A <c>StringComparison</c> member</param>
    /// <returns><c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
    [SupportedOSPlatform("windows")]
    private static bool IsReservedWindowsPath(string path, StringComparison comparison) 
    {
        // The root path of a Windows admin share is not a reserved path.
        path = LocalizeWindowsAdminShare(path, Environment.MachineName, WindowsInstallationDirectory) ?? path;

        return IsReservedBySystem(
            RemoveAlternativeDataStreamSuffix(path), 
            WindowsReservedPaths, 
            comparison
        );
    }

    /// <summary> Checks whether or not the provided path is reserved by Unix. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="comparison">A <c>StringComparison</c> member</param>
    /// <returns><c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
    private static bool IsReservedUnixPath(string path, StringComparison comparison)
    {
        // Unlike Windows, a Unix root path is reserved.
        if (path == "/") { return true; }

        if (IsWsl && IsReservedWslPath(path, _wslMountRoot.Value)) { return true; }

        // FreeBSD stores the user home directory in "/usr/home" on many systems. 
        // In this unique edge case a path inside "/usr/" is not reserved as it belongs to a non-root user.
        if (OperatingSystem.IsFreeBSD() && IsReservedBySystem(path, ["/usr/home"], comparison)) { return false; }

        return IsReservedBySystem(path, UnixReservedPaths, comparison);
    }

    /// <summary> Used by <c>IsReservedWindowsPath</c> and <c>IsReservedUnixPath</c> </summary>
    /// <param name="path">The path to check against reservation lists.</param>
    /// <param name="systemPaths">A list of reserved paths that <c>path</c> will be checked against.</param>
    /// <param name="comparison">A StringComparison enum used for the comparison.</param>
    /// <returns>Returns <c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
    private static bool IsReservedBySystem(string path, string[] systemPaths, StringComparison comparison)
    {
        foreach (var systemPath in systemPaths)
        {
            if (path.Equals(systemPath, comparison)) { return true; }

            var endsWithSeperator = systemPath.EndsWith(Path.DirectorySeparatorChar) || 
                                    systemPath.EndsWith(Path.AltDirectorySeparatorChar);
            
            var withSeperator = endsWithSeperator ? 
                                systemPath : 
                                systemPath + Path.DirectorySeparatorChar;
            
            var withAltSeperator = endsWithSeperator ? 
                                   systemPath : 
                                   systemPath + Path.AltDirectorySeparatorChar;

            var startsWithSeperator = path.StartsWith(withSeperator, comparison) || 
                                      path.StartsWith(withAltSeperator, comparison);

            if (startsWithSeperator) { return true; }
        }
        return false;
    }

    /// <summary> Checks whether or not the provided path contains any variation of the Windows Device Namespace escape chars. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c> if the provided path contains a variation of the Windows Device Namespace escape chars. </returns>
    private static bool IsWindowsDeviceNamespace(string path)
    {
        return path.StartsWith(@"\\.\", StringComparison.Ordinal) ||
               path.StartsWith(@"\\?\", StringComparison.Ordinal) ||
               path.StartsWith("//./", StringComparison.Ordinal) ||
               path.StartsWith("//?/", StringComparison.Ordinal);
    }

    /// <summary> Checks whether or not the provided path is reserved for Windows Device names. </summary>
    /// <param name="path">The path to validate.</param>
    /// <returns>Returns <c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
    [SupportedOSPlatform("windows")]
    private static bool HasWindowsReservedDeviceName(string path)
    {
        var pathSegments = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var pathSegment in pathSegments)
        {
            var trimmedPathSegment = pathSegment.TrimEnd([' ', '.']);
            var baseDeviceName = trimmedPathSegment;

            var index = trimmedPathSegment.IndexOf('.');
            if (index >= 0) { baseDeviceName = trimmedPathSegment[..index]; }

            if (WindowsReservedDeviceNames.Contains(baseDeviceName)) { return true; }
        }
        return false;
    }

    /// <summary> Determines whether or not the provided path contains substring chars as defined by Subscripts. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c> if the path contains at least one of the characters in <see cref="SubscriptAndSuperscriptChars"/>, otherwise <c>false</c></returns>
    [SupportedOSPlatform("windows")]
    private static bool HasSubscriptChars(string path) => SubscriptAndSuperscriptChars.Any(path.Contains);

    /// <summary> A runtime safe wrapper around <c>Path.GetFullPath</c> that swallows errors, unless a debugger is attached.</summary>
    /// <param name="path">The path for which the caller requests an absolute path. </param>
    /// <param name="fullPath">The resolved absolute path or a null value if an exception occurs.</param>
    /// <returns><c>true</c> if the resolution operation succeeded, otherwise <c>false</c></returns>
    private static bool TryGetFullPath(string? path, out string? fullPath)
    {
        fullPath = default;
        
        try { 

            if (PathIsEmptyOrTooLong(path, out var exc)) { throw exc!; }
            
            fullPath = Path.GetFullPath(path!); 

            // When resolving the absolute path of a short relative path
            // there is a risk that the absolute path is larger than supported.
            if (PathIsEmptyOrTooLong(fullPath, out exc)) { fullPath = default; throw exc!; }

            return true; 
        }
        
        #if DEBUG
            
        catch (Exception ex) { 
            Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(TryGetFullPath)}(\"{path}\")");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
            return false;
        }
        
        #else 

        catch { return false; }

        #endif
            
    }

    # endregion

    # region UnixFileType declaration, and mapping functions.

    /// <summary> Represents the file type of a provided Unix path.</summary>
    public enum UnixFileType { 

        /// <summary> Unix file types are not supported on this platform; this is used for handling cross compatibility with Windows 10/11. </summary>
        None, 

        /// <summary> A named pipe (FIFO => First In First Out) </summary>
        Fifo,


#pragma warning disable CS1574 
        // XML comment has cref attribute that could not be resolved
        /// <summary> A character device is defined as any input device that can recieve a character stream. </summary>
        /// <remarks> 
        /// Used by <see cref="SafePath.Tests.LiveTests.DevNullIsACharacterDevice"/>.
        /// </remarks>
        CharacterDevice,
#pragma warning restore CS1574 // XML comment has cref attribute that could not be resolved

        /// <summary> A reference to a directory. </summary>
        Directory, 

        /// <summary> A block device is defined similarly to a CharacterDevice; defined as any input device that can read and write blocks of data. </summary>
        BlockDevice,

        /// <summary> A plain old file, nothing special, no extra flags, or purposes other than storing data of some kind.</summary>
        RegularFile, 

        /// <summary> A symbolic link to another path. </summary>
        Symlink, 

        /// <summary>
        /// A socket created (typically by a browser process) to facilate the transmission of data between processes running on different systems. <br/>
        /// An exception to this, is running a WebSocket on localhost, which requires a seperate loopback interface to complete. <br/>
        /// Notably, Domain Sockets are not subject to this restriction.
        /// </summary>
        [UnsupportedOSPlatform("linux")]
        [UnsupportedOSPlatform("macos")]
        [UnsupportedOSPlatform("windows")]
        NetworkSocket,
        
        /// <summary> A Unix Domain socket used for transmitting and receiving packets of data across system processes through I/O calls. </summary>
        /// <remarks> 
        /// A network socket differs from a Unix Domain socket in the following ways:
        /// <list type="bullet">
        ///
        /// <item> 
        /// A network socket requires a loopback interface to communicate over localhost, whereas a Unix Domain socket does so directly.
        /// </item>
        /// 
        /// <item>
        /// A network socket requires a persistent connection to the server transmitting the content; 
        /// A Unix Domain socket is not subject to this restriction.
        /// </item>
        /// 
        /// <item>
        /// A network socket operates at RING3 over a network protocol such as HTTP(S)/1.0, HTTP(S)/2, HTTP(S)/3, TCP/IP, QUIC, etc;
        /// A Unix Domain socket are much lower level; occuring entirely at the kernel level (RING0), allowing inter-process communication over a shared endpoint.
        /// </item>
        /// </list>
        /// </remarks>
        DomainSocket, 

        /// <summary> The Unix file type could not be resolved. </summary>
        Unknown 
    }

    /// <summary> Resolves the UnixFileType of the provided path using lstat(2) or statx(2). </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <returns>
    /// <b>Windows</b> machines will always return <see cref="UnixFileType.None"/>, or throw an exception if <paramref name="path"/> is invalid.<br/>
    /// <b>Unix-like</b> machines, will return the appropriate <see cref="UnixFileType"/>
    /// </returns>
    public static UnixFileType GetUnixFileType(string path)
    {
        ThrowIfPathIsInvalid(path);

        if (OperatingSystem.IsWindows()) { return UnixFileType.None; }
        // The Darwin, BSD, and Linux kernels all follows links containing trailing separators.
        // This avoids that edge case.
        var sanitizedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

        var exitCode = LStatManaged(sanitizedPath, out var st);

        if (exitCode is ENOENT or ENOTDIR) { return UnixFileType.None; }
        if (exitCode != 0) { throw ToException(exitCode, path); }

        return ToUnixFileType(st.st_mode);
    }

    /// <summary> Maps the various type_t bits of a raw <c>st_mode</c> to a <see cref="UnixFileType"/> member. </summary>
    /// <remarks> As of SafePath v1.0.0.0-rc1, this functionality was moved out of <c>GetUnixFileType</c>. <br/>
    /// <see cref="PathIdentity"/> now utilizes the same mapping function as SafePath's API. 
    /// </remarks>
    /// <param name="mode">The raw st_mode value from <c>lstat(2)/statx(2)</c>.</param>
    /// <returns>The appropriate <see cref="UnixFileType"/>, or <c>Unknown</c> if the type_t bits are not recognized.</returns>
    internal static UnixFileType ToUnixFileType(uint mode)
    {
        return (mode & S_IFMT) switch
        {
            S_IFIFO => UnixFileType.Fifo,

            // This currently unused by SafePath, see the XDoc comments for the rationale behind this decision.
            S_IFCHR => UnixFileType.CharacterDevice,
            S_IFDIR => UnixFileType.Directory,
            S_IFBLK => UnixFileType.BlockDevice,
            S_IFREG => UnixFileType.RegularFile,
            S_IFLNK => UnixFileType.Symlink,
            S_IFSOCK => UnixFileType.DomainSocket,
            _ => UnixFileType.Unknown,
        };
    }

    #endregion

    # region Internal Unix / Linux Stat constant declarations.

    /// <summary> The bitmask used for by lstat(2) and statx(2) for bitwise AND operations on the path's stat.st_mode. </summary>
    /// <remarks> When compared, the result will be one of the following:
    /// <list type="bullet">
    /// <item> <c>S_IFIFO </c> => UnixFileType.Fifo </item>
    /// <item> <c>S_IFCHR </c> => UnixFileType.CharacterDevice </item>
    /// <item> <c>S_IFDIR </c> => UnixFileType.Directory </item>
    /// <item> <c>S_IFBLK </c> => UnixFileType.BlockDevice </item>
    /// <item> <c>S_IFREG </c> => UnixFileType.RegularFile </item>
    /// <item> <c>S_IFLNK </c> => UnixFileType.Symlink </item>
    /// <item> <c>S_IFSOCK</c> => UnixFileType.DomainSocket </item>
    /// </list>
    /// </remarks>
    internal const uint S_IFMT = 0xF000;
    
    /// <summary> Maps to <c>UnixFileType.Fifo</c> </summary>
    internal const uint S_IFIFO = 0x1000;

    /// <summary> Maps to <c>UnixFileType.CharacterDevice</c> </summary>
    internal const uint S_IFCHR = 0x2000;

    /// <summary> Maps to <c>UnixFileType.Directory</c> </summary>
    internal const uint S_IFDIR = 0x4000;

    /// <summary> Maps to <c>UnixFileType.BlockDevice</c> </summary>    
    internal const uint S_IFBLK = 0x6000;

    /// <summary> Maps to <c>UnixFileType.RegularFile</c> </summary>
    internal const uint S_IFREG = 0x8000;

    /// <summary> Maps to <c>UnixFileType.Symlink</c> </summary>
    internal const uint S_IFLNK = 0xA000;

    /// <summary> Maps to <c>UnixFileType.DomainSocket</c> </summary>
    internal const uint S_IFSOCK = 0xC000;

    /// <summary> The size of the buffer provided to the kernel. This is set to 1024 to prevent overflow during scratch operations. </summary>
    internal const short StatBufferSize = 1024;

    /// <summary> AT_FDCWD is consistent across all supported Linux architectures, however on macOS/FreeBSD it differs. </summary>
    internal static int AT_FDCWD => 
        OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD() ? -100 : 
        OperatingSystem.IsMacOS() ? -0x2 :
        throw new PlatformNotSupportedException("AT_FDCWD is only defined on Unix-like and Linux machines.");

    /// <summary> AT_SYMLINK_NOFOLLOW instructs statx(2) to avoid following symlinks; This mimicks the behavior of lstat(2). </summary>
    internal const int AT_SYMLINK_NOFOLLOW = 0x100;

    /// <summary> Want/got stx_mode &amp; S_IFMT  </summary>
    /// <remarks>Reference: https://github.com/torvalds/linux/blob/master/include/uapi/linux/stat.h#L204</remarks>
    internal const byte STATX_TYPE = 0x1;

    /// <summary> Want/got stx_mode &amp; ~S_IFMT </summary>
    /// <remarks>Reference: https://github.com/torvalds/linux/blob/master/include/uapi/linux/stat.h#L205</remarks>
    internal const byte STATX_MODE = 0x2;

    /// <summary>Want/got stx_ino </summary>
    /// <remarks>Reference: https://github.com/torvalds/linux/blob/master/include/uapi/linux/stat.h#L211</remarks>
    internal const short STATX_INO = 0x100;

    /// <summary>Want/got stx_btime. </summary>
    /// <remarks>Reference: https://github.com/torvalds/linux/blob/master/include/uapi/linux/stat.h#L215</remarks>
    internal const uint STATX_BTIME = 0x800;

    /// <summary> 
    /// The mask argument provided to <c>statx()</c> that is used to tell the kernel which fields the caller is requesting. <br/>
    /// Performs the bitwise or operation: <c>STATX_TYPE | STATX_MODE | STATX_INO </c>
    /// </summary>
    internal const uint STATX_MASK = STATX_TYPE | STATX_MODE | STATX_INO;

    # endregion

    # region Internal Stat and StatLayout declarations

    /// <summary> A struct used for tracking the st_dev, st_ino, and st_mode bytes. </summary>
    
    /// <remarks>
    /// As of SafePath v1.0.0.0-rc1, this struct was broken off into <see cref="StatLayout"/>. <br/>
    /// Now stat fields on Linux are read from a buffer (provided by the kernel) using the offsets defined in the newly implemented <see cref="StatLayout"/>. <br/> 
    /// Previously an explicit layout was used for marshalling, however, this was extremely brittle, only supporting x86 glibc/musl. <br/>
    /// This API change allowed for the inclusion of glibc/musl support on ARM64 (aarch64). <br/>
    /// 
    /// Reference: https://linux.die.net/man/2/lstat#:~:text=struct%20stat%20%7B 
    /// </remarks>
    internal struct Stat
    {
        /// <summary> ID of device containing file </summary>
        public ulong st_dev;

        /// <summary> inode number </summary>
        public ulong st_ino;

        /// <summary> protection </summary>
        public uint st_mode;

        /// <summary> creation time in nanoseconds, or 0 if the file system does not record it </summary>
        public Int128 st_birthtime;
    }

    /// <summary> Represents the name and offsets used by SafePath for accurate marshalling on a per-platform basis. </summary>
    /// <param name="Name">The name shown in unit tests and debug logs.</param>
    /// <param name="DeviceOffset">The 64-bit st_dev field's byte offset.</param>
    /// <param name="DeviceSize">The size (in bytes) of the st_dev field; this will either be <c>4</c> or <c>8</c>.</param>
    /// <param name="InodeOffset">The 64-bit st_ino field's byte offset.</param>
    /// <param name="ModeOffset">The 16-bit mode_t field's byte offset.</param>
    /// <param name="CreationTimeOffset">The 16-bit byte offset of the creation time (a 64-bit second count followed by nanoseconds).</param>
    internal readonly record struct StatLayout(
        string Name, 
        int DeviceOffset, 
        byte DeviceSize, 
        int InodeOffset, 
        short ModeOffset, 
        short CreationTimeOffset
    );

    /// <summary> 
    /// Unlike <c>stat(2)/lstat(2)</c> which utilize a different layout on a per architecture basis, statx(2) thankfully has a consistent layout.
    /// </summary>
    /// <remarks> Offsets: 
    /// <list type="bullet"> 
    /// <item><c>stx_mask</c> is a <c>UInt32</c> at offsets <c>0</c> through <c>3</c>.</item>
    /// <item><c>stx_blksize</c> is a <c>UInt32</c> at offsets <c>4</c> through <c>7</c>.</item>
    /// <item><c>stx_attributes</c> is a <c>UInt64</c> at offsets <c>8</c> through <c>15</c>.</item>
    /// <item><c>stx_nlink</c> is a <c>UInt32</c> at offsets <c>16</c> through <c>19</c>.</item>
    /// <item><c>stx_uid</c> is a <c>UInt32</c> at offsets <c>20</c> through <c>23</c>.</item>
    /// <item><c>stx_gid</c> is a <c>UInt32</c> at offsets <c>24</c> through <c>27</c>.</item>
    /// <item><c>stx_mode</c> is a <c>UInt16</c> at offsets <c>28</c> and <c>29</c>.</item>
    /// <item><c>__spare0</c> is a <c>UInt16</c> at offsets <c>30</c> and <c>31</c>.</item>
    /// <item><c>stx_ino</c> is a <c>UInt64</c> at offsets <c>32</c> through <c>39</c>.</item>
    /// <item><c>stx_size</c> is a <c>UInt64</c> at offsets <c>40</c> through <c>47</c>.</item>
    /// <item><c>stx_blocks</c> is a <c>UInt64</c> at offsets <c>48</c> through <c>55</c>.</item>
    /// <item><c>stx_attributes_mask</c> is a <c>UInt64</c> at offsets <c>56</c> through <c>63</c>.</item>
    /// <item><c>stx_atime</c> is a <c>statx_timestamp</c> at offsets <c>64</c> through <c>79</c>.</item>
    /// <item><c>stx_btime</c> is a <c>statx_timestamp</c> at offsets <c>80</c> through <c>95</c>.</item>
    /// <item><c>stx_ctime</c> is a <c>statx_timestamp</c> at offsets <c>96</c> through <c>111</c>.</item>
    /// <item><c>stx_mtime</c> is a <c>statx_timestamp</c> at offsets <c>112</c> through <c>127</c>.</item>
    /// <item><c>stx_rdev_major</c> is a <c>UInt32</c> at offsets <c>128</c> through <c>131</c>.</item>
    /// <item><c>stx_rdev_minor</c> is a <c>UInt32</c> at offsets <c>132</c> through <c>135</c>.</item>
    /// <item><c>stx_dev_major</c> is a <c>UInt32</c> at offsets <c>136</c> through <c>139</c>.</item>
    /// <item><c>stx_dev_minor</c> is a <c>UInt32</c> at offsets <c>140</c> through <c>143</c>.</item>
    /// </list>
    /// </remarks>
    internal static readonly StatLayout LinuxLayout = new(
        Name: "Linux [statx(2)]", 
        DeviceOffset: 136, 
        DeviceSize: 8, 
        InodeOffset: 32,
        ModeOffset: 28,
        CreationTimeOffset: 80
    );

    /// <summary>
    /// Supports macOS 12+ using the $INODE64 symbols, marshalling is done with <see cref="Stat"/> on both Intel and Silicon machines. 
    /// </summary>
    /// <remarks> 
    /// <list type="bullet"> 
    /// <item><c>st_dev</c> is an <c>Int32</c> at offsets <c>0</c> through <c>3</c>.</item>
    /// <item><c>st_mode</c> is a <c>UInt16</c> at offsets <c>4</c> and <c>5</c>.</item> 
    /// <item><c>st_nlink</c> is a <c>UInt16</c> at offsets <c>6</c> and <c>7</c>.</item>
    /// <item><c>st_ino</c> is a <c>UInt64</c> at offsets <c>8</c> through <c>15</c>.</item>
    /// <item><c>st_uid</c> is a <c>UInt32</c> at offsets <c>16</c> through <c>19</c>.</item>
    /// <item><c>st_birthtimespec</c> is a <c>timespec</c> at offsets <c>80</c> through <c>95</c>.</item>
    /// </list>
    /// </remarks>
    internal static readonly StatLayout macOSLayout = new(
        Name: "macOS [lstat]",
        DeviceOffset: 0,
        DeviceSize: 4,
        InodeOffset: 8,
        ModeOffset: 4,
        CreationTimeOffset: 80
    );

    /// <summary> 
    /// Supports FreeBSD 12+ using <see cref="Stat"/> through the same marshalling as <see cref="macOSLayout"/> (with different types/offsets).
    /// </summary>
    /// <remarks> 
    /// <list type="bullet">
    /// <item><c>st_dev</c> is a <c>UInt64</c> at offset <c>0</c> through <c>7</c>.</item>
    /// <item><c>st_ino</c> is a <c>UInt64</c> at offset <c>8</c> through <c>15</c>.</item>
    /// <item><c>st_nlink</c> is a <c>UInt64</c> at offset <c>16</c> through <c>23</c>.</item>
    /// <item><c>st_mode</c> is a <c>UInt16</c> at offset <c>24</c> and <c>25</c>.</item>
    /// <item><c>st_padding0</c> is a <c>UInt16</c> at offset <c>26</c> and <c>27</c>.</item>
    /// <item><c>st_uid</c> is a <c>UInt32</c> at offsets <c>28</c> through <c>31</c>.</item>
    /// <item><c>st_birthtim</c> is a <c>timespec</c> at offsets <c>96</c> through <c>111</c>.</item>
    /// </list>
    /// </remarks>
    internal static readonly StatLayout FreeBsdLayout = new(
        Name: "FreeBSD [lstat]",
        DeviceOffset: 0,
        DeviceSize: 8,
        InodeOffset: 8,
        ModeOffset: 24,
        CreationTimeOffset: 96
    );

    /// <summary> The <see cref="StatLayout"/> associated with the current Unix-like/Linux platform, or <c>null</c> on Windows. </summary>
    internal static StatLayout? CurrentLayout =>
        OperatingSystem.IsLinux() ? LinuxLayout :
        OperatingSystem.IsMacOS() ? macOSLayout :
        OperatingSystem.IsFreeBSD() ? FreeBsdLayout :
        null;

    # endregion

    # region Internal Stat utility functions

    /// <summary> Decodes the provided <paramref name="buffer"/> using the provided <paramref name="layout"/>.</summary>
    /// <remarks> All supported platforms use LE, so the output does not require byte order reversal. </remarks>
    /// <param name="layout">A <c>StatLayout</c> object containing a descripion, field offsets, and the st_dev size (in bytes) either 4 or 8.</param>
    /// <param name="buffer">The raw buffer written by the kernel (stored as a <c>ReadOnlySpan&lt;byte&gt;</c>).</param>
    /// <returns>A <see cref="Stat"/> holding the decoded fields.</returns>
    internal static Stat Decode(StatLayout layout, ReadOnlySpan<byte> buffer)
    {   
        // Decodes the 128 bit "st_birthtime" from the unmanaged buffer returned by the kernel from a native call to statx(2).
        static Int128 GetStatxBirthTime(StatLayout layout, ReadOnlySpan<byte> buffer)
        {
            // the first 64 bits of the buffer is the creation time of the file in seconds since epoch.
            var secondCount = MemoryMarshal.Read<long>(buffer[layout.CreationTimeOffset..]);

            // Converting the secondCount into a nanosecond representation avoids misaligned from long to Int128.
            var nanosecondEquivalent = (Int128)secondCount * 1_000_000_000;

            // The remaining 64 bits of the buffer is the nanoseconds that had passed before another second had elapsed. 
            var nanosecondCount = MemoryMarshal.Read<int>(buffer[(layout.CreationTimeOffset + sizeof(long))..]);

            return nanosecondEquivalent + nanosecondCount;
                
        }

        return new Stat
        {
            st_mode = MemoryMarshal.Read<ushort>(buffer[layout.ModeOffset..]),
            
            st_dev = layout.DeviceSize == 4
                ? MemoryMarshal.Read<uint>(buffer[layout.DeviceOffset..])
                : MemoryMarshal.Read<ulong>(buffer[layout.DeviceOffset..]),
            
            st_ino = MemoryMarshal.Read<ulong>(buffer[layout.InodeOffset..]),

            st_birthtime = GetStatxBirthTime(layout, buffer)
        };
    }

    /// <summary>
    /// A managed wrapper around <c>statx(2)</c> and <c>lstat(2)</c> with platform appropriate offset marshalling. <br/><br/>
    /// <b>Breakdown:</b> <br/>
    /// <list type="bullet">
    /// <item> <b>Windows:</b> Not supported; Calls on Windows will result in an InvalidOperationException. </item>
    /// <item> <b>Linux:</b> Uses <c>statx(2)</c> with the <see cref="StatLayout"/> at <see cref="LinuxLayout"/>.</item>
    /// <item> <b>macOS 12+</b> and <b>FreeBSD 12+</b>: Both use <c>lstat(2)</c> with <see cref="macOSLayout"/> and <see cref="FreeBsdLayout"/> respectively.</item>
    /// </list> 
    /// </summary>
    /// <remarks>
    /// <b>Note:</b> A final symlink is never followed, so it is entirely possible that the target does not exist; caller be warned.
    /// </remarks>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="result">The decoded fields, only valid if the return value is 0.</param>
    /// <returns>An int representing the exit code of the native <c>lstat/statx</c> calls. <br/>
    /// <c>0</c> on success or the error number associated with the failed call.
    /// </returns>
    internal static int LStatManaged(string path, out Stat result) => StatManaged(path, followLinks: false, out result);

    /// <summary> The call behind <see cref="LStatManaged"/>, which can also follow a final link to its target. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="followLinks">
    /// Whether or not the call should follow a target to a final link, instead of opening the path itself.
    /// </param>
    /// <param name="result">The decoded fields, only valid if the return value is 0.</param>
    /// <returns><inheritdoc cref="LStatManaged" path="/returns"/></returns>
    private static int StatManaged(string path, bool followLinks, out Stat result)
    {
        // Instantiates a Stat struct using the default value associated with each of the member's types.
        result = default;

        if (OperatingSystem.IsWindows()) {
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, [
                    $"An invalid call was made to {nameof(LStatManaged)}.",
                    "The caller in the stacktrace above, should include a guard clause."
                ])
            );
        }

        var layout = CurrentLayout;
        if (layout is null) { return -1; }

        var buffer = new byte[StatBufferSize];
        try
        {
            // Linux machines call StatxNative(AT_FDCWD, path, flags, mask, buffer)
            // Intel Macs call LStatNativeIntelMac(path, buffer) 
            // All other supported platforms call LStatNativeUnix(path, buffer)
            var exitCode = 
                OperatingSystem.IsLinux() ? 
                  StatxNativeLinux(
                    dirfd: AT_FDCWD, 
                    pathname: path,
                    flags: followLinks ? 0 : AT_SYMLINK_NOFOLLOW, 
                    mask: STATX_MASK | STATX_BTIME, 
                    buffer
                ) : IsIntelMac ? 
                        (followLinks ? StatNativeIntelMac(path, buffer) : LStatNativeIntelMac(path, buffer)) : 
                        (followLinks ? StatNativeOtherUnix(path, buffer) : LStatNativeOtherUnix(path, buffer));

            if (exitCode != 0)
            {
                var errorNumber = Marshal.GetLastPInvokeError();
                return errorNumber == 0 ? -1 : errorNumber;
            }

            return TryDecode(layout.Value, buffer, out result) ? 0 : -1;
        }

        // Handling cases where musl is present but the version is 1.2.4 and older.
        // In such a case, statx(2) is not present.
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException) { 
            return StatUnavailable; 
        }
        
        #if DEBUG

        catch (Exception ex) {
            Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(LStatManaged)}(\"{path}\")");
            Console.WriteLine($"[DEBUG]: Error: {ex}");
            return -1;
        }

        # else 
        catch { return -1; }

        #endif
        
    }

    /// <summary> Decodes a buffer after a successful native call, on Linux the kernel must have returned every field SafePath needs. </summary>
    /// <param name="layout">The layout of the current platform.</param>
    /// <param name="buffer">The buffer filled by the kernel.</param>
    /// <param name="result">The decoded fields.</param>
    /// <returns><c>true</c> if the kernel buffer provided the expected fields, otherwise <c>false</c></returns>
    internal static bool TryDecode(StatLayout layout, byte[] buffer, out Stat result)
    {
        result = default;

        // Validating the fields received from the kernel if the current machine is running Linux.
        if (OperatingSystem.IsLinux() && (MemoryMarshal.Read<uint>(buffer) & STATX_MASK) != STATX_MASK) { 
            return false; 
        }

        // Safely decoding the buffer following a successful validation pass-through.
        result = Decode(layout, buffer);
        return true;
    }

    # endregion

    # region Native Unix/Linux interop functions

    /// <summary> A native statx(2) call for all Linux machines with glibc 2.28+ or musl 1.2.5+.</summary>
    /// <remarks>
    /// References: <br/>
    /// glibc: https://www.man7.org/linux/man-pages/man2/statx.2.html#HISTORY:~:text=Linux%204%2E11%2C%20glibc%202%2E28%2E <br/>
    /// musl: https://musl.libc.org/releases.html#:~:text=This%20release%20adds%20extension%20functions%20statx
    /// docs: https://aquasecurity.github.io/tracee/v0.16/docs/events/builtin/syscalls/statx/#arguments
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "statx", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int StatxNativeLinux(int dirfd, string pathname, int flags, uint mask, [In, Out] byte[] buffer);

    /// <summary> 
    /// A native lstat(2) call for:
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
    /// <item>macOS 12.7: https://man.freebsd.org/cgi/man.cgi?query=lstat%26apropos=0%26sektion=2%26manpath=macOS+12.7.3%26format=html</item>
    /// 
    /// <item>macOS 26.7: https://man.freebsd.org/cgi/man.cgi?query=lstat%26apropos=0%26sektion=2%26manpath=macOS+26.7%26format=html</item>
    /// 
    /// <item>FreeBSD 12.0: https://man.freebsd.org/cgi/man.cgi?query=lstat%26apropos=0%26sektion=2%26manpath=FreeBSD+12.0-RELEASE%26format=html</item>
    /// 
    /// <item>FreeBSD 15.2-Stable: https://man.freebsd.org/cgi/man.cgi?query=lstat%26apropos=0%26sektion=2%26manpath=FreeBSD+15.2-STABLE%26format=html</item>
    /// </list>
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "lstat", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int LStatNativeOtherUnix(string path, [In, Out] byte[] buffer);

    /// <summary> A native stat(2) call, which follows a target symlink; for supported hosts see <see cref="LStatNativeOtherUnix"/>. </summary>
    [LibraryImport("libc", EntryPoint = "stat", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int StatNativeOtherUnix(string path, [In, Out] byte[] buffer);

    /// <summary> A native lstat(2) call on macOS x64 (Intel) machines. </summary>
    /// <remarks>The inclusion of <b>"$INODE64"</b> in the <c>EntryPoint</c> ensures <b>_DARWIN_FEATURE_64_BIT_INODE</b> is defined. <br/>
    /// Reference: https://man.freebsd.org/cgi/man.cgi?query=stat&amp;apropos=0&amp;sektion=2&amp;manpath=macOS+26.7&amp;format=html#:~:text=%2F%2A%20when%20%5FDARWIN%5FFEATURE%5F64%5FBIT%5FINODE%20is%20defined%20%2A%2F
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "stat$INODE64", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int StatNativeIntelMac(string path, [In, Out] byte[] buffer);

    /// <summary> A native lstat(2) call on macOS x64 (Intel) machines. </summary>
    /// <remarks>The inclusion of <b>"$INODE64"</b> in the <c>EntryPoint</c> ensures <b>_DARWIN_FEATURE_64_BIT_INODE</b> is defined. <br/>
    /// Reference: https://man.freebsd.org/cgi/man.cgi?query=stat&amp;apropos=0&amp;sektion=2&amp;manpath=macOS+26.7&amp;format=html#:~:text=%2F%2A%20when%20%5FDARWIN%5FFEATURE%5F64%5FBIT%5FINODE%20is%20defined%20%2A%2F
    /// </remarks>
    [LibraryImport("libc", EntryPoint = "lstat$INODE64", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int LStatNativeIntelMac(string path, [In, Out] byte[] buffer);
    
    # endregion
    
}
