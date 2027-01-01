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

/// WSL specific detection and path classification logic.
public static partial class Library
{
    /// <summary> The maximum number of encountered symlinks before a path is treated as a loop. </summary>
    private const int MaxLinkDepth = 40;

    /// <summary> Linux directories that are reserved on any drive that WSL mounts. </summary>
    private static readonly string[] WslReservedLinuxDirectories = ["/init", "/mnt/wslg"];

    /// <summary> Windows directories that are reserved on any drive that WSL mounts. </summary>
    private static readonly string[] WslReservedWindowsDirectories =
    [
        "Windows", "Program Files", "Program Files (x86)", "ProgramData",
        "System Volume Information", "$Recycle.Bin", "Recovery",
    ];

    private static readonly Lazy<bool> _isWsl = new(DetectWsl);
    private static readonly Lazy<string> _wslMountRoot = new(() => ReadWslMountRootProperty("/etc/wsl.conf"));

    /// <summary> Whether or not the current host is a Linux distro running under WSL. </summary>
    internal static bool IsWsl => _isWsl.Value;

    /// <summary> Determines whether or not SafePath is running on a Windows Subsystem for Linux guest. </summary>
    /// <returns><c>true</c> if the current OS is a Linux distro running under the WSL kernel, otherwise <c>false</c>. </returns>
    private static bool DetectWsl()
    {
        if (!OperatingSystem.IsLinux()) { return false; }

        try { 
            return File.ReadAllText("/proc/sys/kernel/osrelease")
                       .Contains("microsoft", StringComparison.OrdinalIgnoreCase); 
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary> Reads the <c>root</c> property from the <c>[automount]</c> section of wsl.conf, this defaults to <c>/mnt/</c>. </summary>
    /// <remarks> Reference: https://learn.microsoft.com/en-us/windows/wsl/wsl-config#automount-settings </remarks>
    internal static string ReadWslMountRootProperty(string configPath)
    {
        const string defaultValue = "/mnt/";
        string[] lines;

        try { lines = File.ReadAllLines(configPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return defaultValue; }

        var inAutomountSection = false;

        foreach (var line in lines.Select(l => l.Trim()))
        {
            // Entering the [automount] section.
            if (line.StartsWith('[')) {
                inAutomountSection = line.Equals("[automount]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            var separatorIndex = line.IndexOf('=');

            var shouldSkip = 
                !inAutomountSection || // The current session is not [automount]
                separatorIndex < 0 ||  // The current property doesn't have a value assigned.
                // The current property's name is not "root"
                !line[..separatorIndex].Trim().Equals("root", StringComparison.OrdinalIgnoreCase);
            
            if (shouldSkip) { continue; }

            var valueStartIndex = separatorIndex + 1; 

            var rootPath = line[valueStartIndex..].Trim().Trim('"');

            if (rootPath.StartsWith('/')) { 
                return rootPath.EndsWith('/') ? 
                    rootPath : 
                    $"{rootPath}/"; 
            }
        }

        return defaultValue;
    }

    /// <summary> Whether <paramref name="path"/> is a Windows system directory, or is reserved by WSL. </summary>
    /// <remarks>
    /// This applies to every mounted drive on a Windows host, as the boot drive can't be determined using just a path.
    /// </remarks>
    /// <param name="path">An absolute Unix path.</param>
    /// <param name="mountRoot">The directory that drives are mounted under, ending with <c>/</c>.</param>
    internal static bool IsReservedWslPath(string path, string mountRoot)
    {
        if (IsReservedBySystem(path, WslReservedLinuxDirectories, StringComparison.Ordinal)) { return true; }

        if (!path.StartsWith(mountRoot, StringComparison.Ordinal)) { return false; }

        var remainingPath = path[mountRoot.Length..];

        // A path is not reserved if remainingPath:
        //     1. Has a length less than 3 chars ('c/X' is the shortest supported path).
        //     2. Doesn't start with a lowercase drive letter.
        //     3. Doesn't have a forward slash as its second char.
        var isNotDriveLetter = remainingPath.Length < 3 || 
                            !char.IsAsciiLetter(remainingPath[0]) || 
                            remainingPath[1] != '/';

        if (isNotDriveLetter) { return false; }

        // Now remainingPath is guranteed to:
        //     1. Have a length of atleast 3.
        //     2. Start with a lowercase drive letter.
        //     3. Have a forward slash at index 2.

        var remainingPathNoDriveLetter = remainingPath[2..];


        var segment = remainingPathNoDriveLetter.Split('/')[0] // Retriving the first segment
                                                .Split(':')[0] // Stripping the ADS suffix from the segment, if present.
                                                .TrimEnd('.', ' '); // Trimming trailing dots and whitespace from the segment, if present.

        return WslReservedWindowsDirectories.Contains(segment, StringComparer.OrdinalIgnoreCase);
    }

}
