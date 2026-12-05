using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SafePath;

/// <summary> A lightweight cross-platform library for path classification and validation on Windows, macOS, Linux, and FreeBSD. </summary>
public static partial class Library
{   
    /// <summary> Whether or not the current platform is a Unix-like machine. </summary>
    private static readonly bool IsUnixLike = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD();
    
    /// <summary>
    /// Return true if the caller is on a Unix-like or Windows 10/11 machine, otherwise throws a <c>PlatformNotSupportedException.</c>
    /// </summary>
    /// <remarks>This variable is not used in the API, it serves purely as a runtime-check for platform compatibility. </remarks>
    private static readonly bool IsRunningOnSupportedPlatform = 
        (IsUnixLike || OperatingSystem.IsWindowsVersionAtLeast(10, 0, 10240)) ? true : 
            throw new PlatformNotSupportedException(
                "SafePath only supports Windows 10/11, macOS, Linux, and FreeBSD." +
                Environment.NewLine +
                $"Your current platform is: {Environment.OSVersion}"

    );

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
        /// <remarks> Absolute path starts with /dev/* on Unix-like systems, or
        ///     /dev/sdX - SATA, SAS, and USB storage
        ///     /dev/nvme0nX - NVMe storage.
        ///     /dev/vda - a virtual disk on a KVM or cloud guest
        ///     /dev/mmcblk0 - an SD card or eMMC device
        /// </remarks>
        IsBlockDevice = 128,

        /// <summary> Checks if the path represents a directory. </summary>
        /// <remarks> Uses <code>Directory.Exists()</code></remarks>
        IsDirectory = 256,

        /// <summary> Checks if the path represents a file. </summary>
        /// <remarks> Uses <code>File.Exists()</code></remarks>
        IsFile = 512,

        /// <summary> Checks if the path represents a named pipe (fifo). </summary>
        IsPipe = 1024,

        /// <summary> Checks if the path represents a symlink. </summary>
        /// <remarks> Uses <code>Directory.ResolveLinkTarget(path, returnFinalTarget: false)</code> or equivalent.</remarks>
        IsSymlink = 2048,

        /// <summary> Checks if the path represents a Unix socket. </summary>
        IsSocket = 4096,

        /// <summary> Checks if the path is reserved by one of the 4 supported OS. </summary>
        /// <remarks> Uses IsBlockDevice and an extensive list of known root directories that are reserved for OS operations. </remarks>
        IsReserved = 8192,
        
    }


    /// <summary> Represents the result of call to SafePath.Validate(); </summary>
    /// <param name="IsValid">true if the path is valid, otherwise false.</param>
    /// <param name="Requested">A collection of requested PathValidationFlags seperated by the bitwise OR op '|'</param>
    /// <param name="Identified">A collection of identified PathValidationFlags computed by SafePath.Identify()</param>
    /// <param name="FullPath">The absolute path on disk that was resolved using the provided path, or null.</param>
    /// <param name="FailureReason">A nullable string dictating the reason for failure.</param>
    public sealed record PathValidationResult(bool IsValid, ValidationFlags Requested, ValidationFlags Identified, string? FullPath, string? FailureReason);

    /// <summary> Represents data used for determination in SafePath.Evaluate(); </summary>
    /// <param name="Positive">The flag representing a positive match for this condition.</param>
    /// <param name="Negative">The flag representing a negative match for this condition.</param>
    /// <param name="Name">A short identifier for the current condition.</param>
    /// <param name="UnsupportedPlatforms">The platforms that do not support this condition </param>
    public sealed record Condition(ValidationFlags Positive, ValidationFlags Negative, string Name, OSPlatform[] UnsupportedPlatforms);

    /// <summary>
    /// Resolves the current systems root path. <br/>
    /// <b>Windows:</b> A named drive (i.e: <c>C:\</c>) <br/>
    /// <b>Unix-Like:</b> <c>/</c>
    /// </summary>
    private static string? SystemRootPath => Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary> Covers Unix-Like machines; Linux, macOS, FreeBSD, etc. </summary>
    private static readonly string[] UnixReservedPaths =
    [
        "/dev", "/proc", "/sys", "/run", "/var/run", "/boot", "/etc",
        "/bin", "/sbin", "/lib", "/lib32", "/lib64", "/libx32", "/usr/bin",
        "/usr/sbin", "/usr/lib", "/usr/lib32", "/usr/lib64", "/usr/libx32",
        "/System", "/Library", "/Applications", "/Volumes", "/private", "/cores",
        "/compat", "/rescue", "/boot", "/boot/efi",
    ];

    private static readonly string[] Subscripts = [
        "⁰", // U+2070 
     	"¹", // U+0069
     	"²", // U+00B2 
     	"³", // U+00B3 
     	"⁴", // U+2074 
     	"⁵", // U+2075
     	"⁶", // U+2076
     	"⁷", // U+2077
     	"⁸", // U+2078
     	"⁹"  // U+2079
    ];

    /// <summary> Handles </summary>
    private static readonly string[] WindowsReservedPaths = [
        $"{SystemRootPath}Windows", 
        $"{SystemRootPath}Program Files", $"{SystemRootPath}Program Files (x86)", $"{SystemRootPath}ProgramData", 
        $"{SystemRootPath}System Volume Information", $"{SystemRootPath}$Recycle.Bin", $"{SystemRootPath}Recovery",
    ];

    /// <summary> While most of these are not used directly by any modern versions of Windows, they are used indirectly via DOS compatibility layers. </summary>
    private static readonly HashSet<string> WindowsReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase) 
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary> A collection of supported conditional pairings, built from the members of <c>ValidationFlags</c>.</summary>
    private static readonly Condition[] Conditions = [
        new(ValidationFlags.IsBlockDevice, ValidationFlags.IsNotBlockDevice, "a block device", [OSPlatform.Windows]),
        new(ValidationFlags.IsDirectory, ValidationFlags.IsNotDirectory, "a directory", []),
        new(ValidationFlags.IsFile, ValidationFlags.IsNotFile, "a file", []),
        new(ValidationFlags.IsPipe, ValidationFlags.IsNotPipe, "a named pipe (fifo)", [OSPlatform.Windows]),
        new(ValidationFlags.IsSymlink, ValidationFlags.IsNotSymlink, "a symlink", []),
        new(ValidationFlags.IsSocket, ValidationFlags.IsNotSocket, "socket", [OSPlatform.Windows]),
        new(ValidationFlags.IsReserved, ValidationFlags.IsNotReserved, "reserved path", [])
    ];

    /// <summary> Validates that the provided path matches the rules put forth by the requested ValidationFlags. </summary>
    /// <param name="path">The path to use for determination</param>
    /// <param name="requested">The desired <c>ValidationFlags</c> to match against the provided path.</param>
    /// <param name="rejectSubscriptChars">Whether or not subscript characters should be rejected outright, with no exceptions.</param>
    /// <returns>A <see cref="PathValidationResult"/> record containing data collected during the determination process.</returns>
    /// <exception cref="ArgumentException"></exception>
    public static PathValidationResult Validate(string path, ValidationFlags requested, bool rejectSubscriptChars = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        
        if (rejectSubscriptChars && HasSubscriptChars(path)) { throw new ArgumentException("The provided path contains invalid subscript character(s)"); }

        TryGetFullPath(path, out string? fullPath);

        var identified = Identify(path, fullPath);
        var failureString = Evaluate(requested, identified);
        return new PathValidationResult(failureString is null, requested, identified, fullPath, failureString);
    }

    /// <summary> Identifies the POSITIVE flags that pertain to the provided path. </summary>
    /// <remarks> This does not handle the negative flags, those are handled by <see cref="Validate(string, ValidationFlags, bool)"/>. </remarks>
    /// <param name="rawPath">An unsanitized path that will be used to initialize <c>fullPath</c>, if not provided.</param>
    /// <param name="fullPath">The absolute path resolved by Path.GetFullPath()</param>
    /// <returns>A collection of <c>ValidationFlags</c> that pertain to the provided path. </returns>
    private static ValidationFlags Identify(string rawPath, string? fullPath = null)
    {
        ValidationFlags identified = ValidationFlags.None;

        bool fullPathPresent = fullPath is not null;

        // If the fullPath was not provided an attempt is made to safely resolve it.
        if (!fullPathPresent) {
            fullPathPresent = TryGetFullPath(rawPath, out fullPath);

            // If the resolution still fails and/or returns null/whitespace, execution is ended here.
            if (!fullPathPresent || string.IsNullOrWhiteSpace(fullPath)) { return identified; }
        }

        bool isBlockDevice = IsBlockDevice(rawPath);

        // If any of these arms are executed, the previous flag remains applied.
        // This will result in for example `/dev/bin` being resolved as `IsDirectory, IsReserved`
        if (IsReservedPath(rawPath, fullPath, isBlockDevice)) { identified |= ValidationFlags.IsReserved;    }
        if (isBlockDevice)                                    { identified |= ValidationFlags.IsBlockDevice; }
        if (Directory.Exists(fullPath))                       { identified |= ValidationFlags.IsDirectory;   }
        if (File.Exists(fullPath))                            { identified |= ValidationFlags.IsFile;        }
        if (IsPipe(rawPath))                                  { identified |= ValidationFlags.IsPipe;        }
        if (IsSymlink(rawPath))                               { identified |= ValidationFlags.IsSymlink;     }
        if (IsSocket(rawPath))                                { identified |= ValidationFlags.IsSocket;      }

        return identified;
    }

    /// <summary>
    /// Performs a platform check for the provided condition, then validates the identified flags contains the requested flags.
    /// </summary>
    /// <param name="requested">A collection of requested <c>ValidationFlags</c></param>
    /// <param name="identified">A collection of flags that were identified as applying to the provided path.</param>
    /// <param name="condition">The condition whose state will be checked.</param>
    /// <param name="failures">A list of failure messages that occurred.</param>
    private static void CheckConditionState(ValidationFlags requested, ValidationFlags identified, Condition condition, ref List<string> failures)
    {
        foreach (var unsupportedPlatform in condition.UnsupportedPlatforms) 
        { 
            var platform = unsupportedPlatform.ToString();
            if (OperatingSystem.IsOSPlatform(platform)) {
                failures.Add($"{condition.Name} not available on {platform}");
                return;
            }
        
        }

        bool wantsPositive = HasRequested(requested, condition.Positive);
        bool wantsNegative = HasRequested(requested, condition.Negative);
        bool hasPositive = identified.HasFlag(condition.Positive);

        if (wantsPositive && !hasPositive) { failures.Add($"expected {condition.Name}");                }
        else if (wantsNegative && hasPositive)  { failures.Add($"expected not {condition.Name}");            }
        else if (wantsPositive && wantsNegative) { failures.Add($"contradicting flags for {condition.Name}"); }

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

    /// <summary> Determines whether or not the provided path represents a symbolic link to another path on disk. </summary>
    /// <remarks> Notes:
    /// This does not guarantee a file will exist at the path specified by the symlink;
    /// SafePath is lexical in nature such that input can be validated before it is written to disk.
    /// </remarks>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c>If the path represents a symbolic link to another path on disk, otherwise <c>false</c></returns>
    public static bool IsSymlink(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var fileInfo = new FileInfo(path);
                if (fileInfo.LinkTarget is not null) { return true; }
                if (fileInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) { return true; }
            }

            if (Directory.Exists(path))
            {
                var directoryInfo = new DirectoryInfo(path);
                if (directoryInfo.LinkTarget is not null) { return true; }
                if (directoryInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) { return true; }
            }

            var fileInfo2 = new FileInfo(path);
            if (fileInfo2.Exists && fileInfo2.LinkTarget is not null) { return true; }

            var target = File.ResolveLinkTarget(path, returnFinalTarget: false);

            return target is not null;
        }
        catch (Exception ex) {

            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(IsSymlink)}(\"{path}\")");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif

            return false;
        }
    }

    /// <summary> Checks whether or not the provided path is a named pipe (FIFO) </summary>
    /// <param name="path">The path to use for determination</param>
    /// <returns><c>true</c> if the provided path is a named pipe (FIFO), otherwise <c>false</c></returns>
    public static bool IsPipe(string path) => GetUnixFileType(path) == UnixFileType.Fifo;


    /// <summary> Checks whether or not the provided path is a Unix socket. </summary>
    /// <param name="path">The path to use for determination</param>
    /// <returns><c>true</c> if the provided path is a Unix socket, otherwise <c>false</c></returns>
    public static bool IsSocket(string path) => GetUnixFileType(path) == UnixFileType.DomainSocket;


    /// <summary> Checks whether or not the provided path is a Unix socket. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <returns><c>true</c> if the provided path is a Unix socket, otherwise <c>false</c></returns>
    public static bool IsBlockDevice(string path)
    {
        if (GetUnixFileType(path) == UnixFileType.BlockDevice) { return true; }

        var wasRetrieved = TryGetFullPath(path, out string? fullPath);
        
        if (!wasRetrieved) { return false; }
        
        // This generic catchall for '/dev/*' adds a behavior change that is not present in any other Is* function.
        // If a path starts with '/dev/' then it's rejected to prevent overwriting device files.
        return fullPath!.StartsWith("/dev/", StringComparison.Ordinal);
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
    /// </item>
    /// <b>Unix-Like</b><br/>
    /// <item> Checks if the path is a Unix system directory.</item>
    /// </list>
    /// </remarks>
    /// <param name="rawPath">An unsanitized path that will be used to initialize <c>fullPath</c>, if not provided.</param>
    /// <param name="fullPath">The absolute path resolved by Path.GetFullPath()</param>
    /// <param name="knownBlockDevice">If the path was already identified as a block device.</param>
    /// <returns><c>true</c> if the provided path is a reserved system path, otherwise <c>false</c></returns>
    public static bool IsReservedPath(string rawPath, string? fullPath = null, bool? knownBlockDevice = null)
    {
        bool fullPathPresent = fullPath is not null;

        // If the fullPath was not provided an attempt to resolve it safely is attempted.
        if (!fullPathPresent) {
            fullPathPresent = TryGetFullPath(rawPath, out fullPath);

            // If the resolution still fails and/or returns null/whitespace, execution is ended here.
            if (!fullPathPresent || string.IsNullOrWhiteSpace(fullPath)) { return false; }
        }
        
        if (OperatingSystem.IsWindows())
        {
            // Ensuring device namespaces cannot be provided, which if misused can lock up or even break a windows installation; per:
            // https://www.howtogeek.com/windows-cannot-name-a-folder-con/#:~:text=Can%20I%20bypass
            if (IsWindowsDeviceNamespace(fullPath!)) { return true; }
            
            // Rejecting the various windows device paths. 
            if (HasWindowsReservedDeviceName(fullPath!)) { return true; }

            // Rejecting paths matching the system directories from the root of the current Windows installation.
            // An attempt is made to dynamically resolve the active  
            if (IsReservedWindowsPath(fullPath!, StringComparison.OrdinalIgnoreCase)) { return true; }
        }

        else if (IsUnixLike)
        {
            // Setting knownBlockDevice to true will forego a lookup on the full path.
            // If knownBlockDevice is set to true OR IsBlockDevice returns true, the provided path is rejected.
            if (knownBlockDevice ?? IsBlockDevice(fullPath!)) { return true; }
            if (IsReservedUnixPath(fullPath!, StringComparison.Ordinal)) { return true; }
        }

        else { 
            throw new PlatformNotSupportedException(string.Join(' ', [
                "The current device is not supported by SafePath, ",
                "however, it has managed to bypass the runtime platform check",
                 $"{nameof(IsRunningOnSupportedPlatform)}"
            ])); 
        }

        return false;
    }

    /// <summary> Checks whether or not the provided path is reserved by Windows. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="comparison">A <c>StringComparison</c> member</param>
    /// <returns><c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
    private static bool IsReservedWindowsPath(string path, StringComparison comparison) => IsReservedBySystem(path, WindowsReservedPaths, comparison);
    
    /// <summary> Checks whether or not the provided path is reserved by Unix. </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <param name="comparison">A <c>StringComparison</c> member</param>
    /// <returns><c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
    private static bool IsReservedUnixPath(string path, StringComparison comparison) => IsReservedBySystem(path, UnixReservedPaths, comparison);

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
            
            var endsWithSeperator = systemPath.EndsWith(Path.DirectorySeparatorChar) || systemPath.EndsWith(Path.AltDirectorySeparatorChar);
            
            var withSeperator = endsWithSeperator ? systemPath : systemPath + Path.DirectorySeparatorChar;
            var withAltSeperator = endsWithSeperator ? systemPath : systemPath + Path.AltDirectorySeparatorChar;

            var startsWithSeperator = path.StartsWith(withSeperator, comparison) || path.StartsWith(withAltSeperator, comparison);

            if (startsWithSeperator) { return true; }
        }
        
        return false;
    }

    /// <summary> Checks whether or not the provided path is reserved for Windows Device names. </summary>
    /// <param name="path">The path to validate.</param>
    /// <returns>Returns <c>true</c> if the path is reserved, otherwise <c>false</c>.</returns>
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
    /// <returns></returns>
    private static bool HasSubscriptChars(string path) => Subscripts.Any(path.Contains);
    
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

    /// <summary> A runtime safe wrapper around <c>Path.GetFullPath</c> that swallows errors, unless a debugger is attached.</summary>
    /// <param name="path">The path for which the caller requests an absolute path. </param>
    /// <param name="fullPath">The resolved absolute path or a null value if an exception occurs.</param>
    /// <returns><c>true</c> if the resolution operation succeeded, otherwise <c>false</c></returns>
    private static bool TryGetFullPath(string path, out string? fullPath)
    {
        fullPath = null;
        try { 
            fullPath = Path.GetFullPath(path); 
            return true; 
        }
        catch (Exception ex) { 
            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(TryGetFullPath)}(\"{path}\")");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif
            return false;
        }
    }

    /// <summary> Represents the file type a provided Unix path.</summary>
    public enum UnixFileType { 

        /// <summary> Unix file types are not supported on this platform; this is used for handling cross compatibility with Windows 10/11. </summary>
        None, 

        /// <summary> A named pipe (FIFO => First In First Out) </summary>
        Fifo, 

        /// <summary> A character device is defined as any input device that can recieve a character stream. </summary>
        /// <remarks> 
        /// Unused by any callers, however, it is included to handle the following edge case: <br/>
        /// LStat(2) may return S_IFCHR (0x2000), which if not handled, will incorrectly map to UnixFileType.Unknown.
        /// </remarks>
        CharacterDevice,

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

    /// <summary> Resolves the UnixFileType of the provided path using LStat(2). </summary>
    /// <param name="path">The path to use for determination.</param>
    /// <returns>
    /// <b>Windows</b> machines will always return <see cref="UnixFileMode.None"/> <br/>
    /// <b>Unix-like</b> machines, will return the appropriate <see cref="UnixFileMode.None"/>
    /// </returns>
    public static UnixFileType GetUnixFileType(string path)
    {
        if (OperatingSystem.IsWindows()) { return UnixFileType.None; }

        try
        {
            if (LStat(path, out var st) != 0) {  return UnixFileType.None; }

            
            return (st.st_mode & S_IFMT) switch
            {
                S_IFIFO => UnixFileType.Fifo,
                // This is unused by SafePath, see the XDoc comments for the rationale behind this decision.
                S_IFCHR => UnixFileType.CharacterDevice,
                S_IFDIR => UnixFileType.Directory,
                S_IFBLK => UnixFileType.BlockDevice,
                S_IFREG => UnixFileType.RegularFile,
                S_IFLNK => UnixFileType.Symlink,
                S_IFSOCK => UnixFileType.DomainSocket,
                _ => UnixFileType.Unknown,
            };
        }
        catch (Exception ex) {
            #if DEBUG
                Console.WriteLine($"[DEBUG]: An exception occured on a call to {nameof(GetUnixFileType)}(\"{path}\")");
                Console.WriteLine($"[DEBUG]: Error: {ex}");
            #endif
            return UnixFileType.None;
        }
    }

    /// <summary> The bitmask used for by LStat(2) for bitwise AND operations on stat.st_mode. </summary>
    /// <remarks> The operation will return one of the following: 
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
    private const uint S_IFMT = 0xF000;
    
    /// <summary> Maps to <c>UnixFileType.Fifo</c> </summary>
    private const uint S_IFIFO = 0x1000;

    /// <summary> Maps to <c>UnixFileType.CharacterDevice</c> </summary>
    private const uint S_IFCHR = 0x2000;

    /// <summary> Maps to <c>UnixFileType.Directory</c> </summary>
    private const uint S_IFDIR = 0x4000;

    /// <summary> Maps to <c>UnixFileType.BlockDevice</c> </summary>    
    private const uint S_IFBLK = 0x6000;

    /// <summary> Maps to <c>UnixFileType.RegularFile</c> </summary>
    private const uint S_IFREG = 0x8000;

    /// <summary> Maps to <c>UnixFileType.Symlink</c> </summary>
    private const uint S_IFLNK = 0xA000;

    /// <summary> Maps to <c>UnixFileType.DomainSocket</c> </summary>
    private const uint S_IFSOCK = 0xC000;

    /// <summary> A managed struct used for marshalling the return fields from calls to LStat(2) </summary>
    /// <remarks>
    /// <b>Note:</b> "<c>lstat()</c> is identical to <c>stat()</c>, except that if path is a symbolic link, 
    /// then the link itself is stat-ed, not the file that it refers to."<br/> 
    /// Reference: https://linux.die.net/man/2/lstat#:~:text=struct%20stat%20%7B 
    /// </remarks>
    [StructLayout(LayoutKind.Explicit)]    
    private struct Stat
    {
        [FieldOffset(0)]
        // ID of device containing file
        public ulong st_dev;

        [FieldOffset(8)]
        // inode number
        public ulong st_ino;

        [FieldOffset(16)]
        // number of hard links
        public ulong st_nlink;

        [FieldOffset(24)]
        // protection
        public uint st_mode;

        [FieldOffset(28)]
        // user ID of owner
        public uint st_uid;

        [FieldOffset(32)]
        // group ID of owner
        public uint st_gid;

        [FieldOffset(40)]
        // device ID (if special file)
        public ulong st_rdev;

        [FieldOffset(48)]
        // total size, in bytes 
        public long st_size;

        [FieldOffset(56)]
        // blocksize for file system I/O
        public long st_blksize;

        [FieldOffset(64)]
        // number of 512B blocks allocated
        public long st_blocks;

        [FieldOffset(72)]
        // time of last access
        public long st_atime;

        // [FieldOffset(80)]
        // /// <summary> time of last access (nanoseconds)
        // public long st_atimensec;

        [FieldOffset(88)]
        // time of last modification 
        public long st_mtime;

        // [FieldOffset(96)]
        // time of last modification (nanoseconds)
        // public long st_mtimensec;
        
        [FieldOffset(104)]
        // time of last status change
        public long st_ctime;

        [FieldOffset(144)]
        // The native call to LStat(2) returns a struct that is 144 bytes in length.
        // LayoutKind.Sequential incorrectly returned a managed struct that was 128 bytes in length
        // This padding is unused by the library but declared to avoid the following <c>AccessViolationException</c>: <br/>
        // "Attempted to read or write protected memory. This is often an indication that other memory is corrupt." <br/>
        public int _padding;
    }

    [LibraryImport("libc", EntryPoint = "lstat", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int LStat(string path, out Stat buf);
}