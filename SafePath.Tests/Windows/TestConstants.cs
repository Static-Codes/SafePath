using System.Diagnostics;

namespace SafePath.Tests.Windows;

public static class Constants
{
    /// <summary> The path on disk to the root directory for the boot drive where Windows is installed on the current host. </summary>
    internal static readonly string SystemRoot = Path.GetPathRoot(
        Environment.GetFolderPath(Environment.SpecialFolder.System)
    ) ?? @"C:\";
}

/// <summary>
/// This class contains various functions that provide extended utility ontop of the .NET 10 BCL, specifically for drive I/O operations on Windows 10/11 hosts.
/// </summary>
internal static class Win32DriveUtilities
{
    
    /// <summary> Creates a virtual drive using an unassigned drive letter. </summary>
    /// <param name="targetDirectory"></param>
    /// <returns></returns>
    internal static string CreateVirtualDrive(string targetDirectory)
    {
        string driveLetter = GetUnusedDriveLetter();
        string driveRoot = $"{driveLetter}:\\";

        if (!TryRunProcessAndReturnOutput("subst.exe", $"{driveLetter}: \"{targetDirectory}\"", out string output))
        {
            // stale mapping from a crashed/interrupted run
            if (output.Contains("already SUBSTed", StringComparison.OrdinalIgnoreCase))
            {
                TryRunProcess("subst.exe", $"{driveLetter}: /d");
                if (TryRunProcessAndReturnOutput("subst.exe", $"{driveLetter}: \"{targetDirectory}\"", out output)) {
                    return driveRoot;
                }
            }
            throw new InvalidOperationException($"Failed to create a virtual drive on: '{driveRoot}' {Environment.NewLine}Error: {output}");
        }

        return driveRoot;
    }

    /// <summary>
    /// Creates a mapped network drive for <paramref name="targetDirectory"/>
    /// </summary>
    /// <param name="targetDirectory">The directory whose contents will be mapped to a network drive/share.</param>
    /// <returns>The path to the mapped network drive, or null, if a failure occurred due to missing UAC permissions.</returns>
    internal static string? CreateMappedNetworkDrive(string targetDirectory)
    {
        string shareName = $"SafePathShare_{Guid.NewGuid():N}";
        string driveLetter = GetUnusedDriveLetter();
        string driveRoot = $"{driveLetter}:\\";
        string uncSharePath = $"\\\\127.0.0.1\\{shareName}";

        // On Windows 10/11 'net.exe share' and 'net.exe use' both require elevated/administrative permissions.
        // If the host did not provide these permissions, the null return value ensures any calling tests are skipped.

        if (!TryRunProcess("net.exe", $"share {shareName}=\"{targetDirectory}\" /grant:Everyone,READ")) {
            return null;
        }

        if (!TryRunProcess("net.exe", $"use {driveLetter}: \"{uncSharePath}\"")) {
            TryRunProcess("net.exe", $"share {shareName} /delete /y");
            return null;
        }

        return driveRoot;
    }

    /// <summary>
    /// Removes the provided network or virtual drive.
    /// </summary>
    /// <param name="driveRoot">The path to the root of the drive to delete/unmap.</param>
    /// <param name="isVirtual">Whether or not <paramref name="driveRoot"/> is a virtual drive or not.</param>
    internal static void RemoveNetworkOrVirtualDrive(string? driveRoot, bool isVirtual)
    {
        if (string.IsNullOrEmpty(driveRoot)) { return; }

        string driveLetter = driveRoot.TrimEnd('\\').TrimEnd(':');

        if (isVirtual) {
            TryRunProcess("subst.exe", $"{driveLetter}: /d");
            return;
        }

        TryGetLocalShareName(driveLetter, out string? shareName);
        
        TryRunProcess("net.exe", $"use {driveLetter}: /delete /y");

        if (!string.IsNullOrEmpty(shareName)) {
            TryRunProcess("net.exe", $"share {shareName} /delete /y");
        }
    }

    /// <summary>
    /// Queries the active drives on the current Windows 10/11 host using <see cref="DriveInfo.GetDrives()"/>. <br/>
    /// 
    /// Starting with <c>Z</c> and working up to <c>A</c>, the first unassigned letter is used. <br/>
    ///     
    /// If all 26 alphabetical characters are assigned to physical, virtual, or network drives, an <see cref="InvalidOperationException"/> is thrown.
    /// </summary>
    /// <returns>The unassigned Windows drive, if no exception is thrown. </returns>
    /// <exception cref="InvalidOperationException"></exception>
    internal static string GetUnusedDriveLetter()
    {
        var used = new HashSet<char>(
            DriveInfo.GetDrives()
                        .Select(d => char.ToUpperInvariant(d.Name[0]))
        );

        for (char letter = 'Z'; letter >= 'A'; letter--)
        {
            if (!used.Contains(letter)) {
                return letter.ToString();
            }
        }

        throw new InvalidOperationException("All 26 alphabetical characters are assigned to active drives.");
    }

    /// <summary>
    /// Queries active local shares using <c>net.exe use</c>, then parses the output until the share is resolved, or there are no more entries to parse.
    /// </summary>
    /// <param name="driveLetter">The alphabetical character assigned to the network share. </param>
    /// <param name="shareName">A nullable string containing either the network share's name or null, if resolution failed. </param>
    /// <returns><c>true</c> if the network share's name was resolved, and <c>false</c> if not.</returns>
    internal static bool TryGetLocalShareName(string driveLetter, out string? shareName)
    {
        shareName = default;
        if (!TryRunProcessAndReturnOutput("net.exe", "use", out string output)) { return false; }

        string prefix = $"{driveLetter}:";
        foreach (string line in output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = line.TrimStart();
            if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { continue; }

            int uncIndex = trimmed.IndexOf(@"\\", StringComparison.Ordinal);
            if (uncIndex < 0) { continue; }

            string uncPart = trimmed[uncIndex..].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            int lastSlash = uncPart.LastIndexOf('\\');

            if (lastSlash >= 0 && lastSlash + 1 < uncPart.Length) {
                shareName = uncPart[(lastSlash + 1)..];
                return shareName is not null;
            }
        }

        return shareName is not null;
    }

    /// <summary>
    /// Calls <see cref="TryRunProcessAndReturnOutput"/>, if the call succeeds, the output is swallowed, if not it is used to throw a <see cref="InvalidOperationException"/>.  
    /// </summary>
    /// <param name="fileName">The filepath (or filename if in $PATH) to the binary to execute.</param>
    /// <param name="arguments">The arguments to pass to <paramref name="fileName"/> when executed.</param>
    /// <exception cref="InvalidOperationException"></exception>
    internal static void RunProcess(string fileName, string arguments)
    {
        if (!TryRunProcessAndReturnOutput(fileName, arguments, out string output)) {
            throw new InvalidOperationException($"{fileName} {arguments} failed: {output}");
        }
    }

    /// <summary>
    /// Calls <see cref="TryRunProcessAndReturnOutput"/> and discards the output. 
    /// </summary>
    /// <param name="fileName">The filepath (or filename if in $PATH) to the binary to execute.</param>
    /// <param name="arguments">The arguments to pass to <paramref name="fileName"/> when executed.</param>
    /// <returns><c>true</c> if the process exit with a zero status code, and <c>false</c> if not.</returns>
    /// <exception cref="InvalidOperationException"></exception>
    internal static bool TryRunProcess(string fileName, string arguments) =>
        TryRunProcessAndReturnOutput(fileName, arguments, out _);


    /// <summary>
    /// Creates a <see cref="ProcessStartInfo"/> using the provided <paramref name="fileName"/> and <paramref name="arguments"/>, then runs that process and captures the output.
    /// </summary>
    /// <param name="fileName">The filepath (or filename if in $PATH) to the binary to execute.</param>
    /// <param name="arguments">The arguments to pass to <paramref name="fileName"/> when executed.</param>
    /// <returns><c>true</c> if the process exit with a zero status code, and <c>false</c> if not.</returns>
    /// <exception cref="InvalidOperationException"></exception>
    internal static bool TryRunProcessAndReturnOutput(string fileName, string arguments, out string output)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var process = Process.Start(psi) ?? 
            throw new InvalidOperationException($"Failed to start a process using: '{fileName}'.");

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        output = string.IsNullOrWhiteSpace(stderr) ? stdout : $"{stdout}{Environment.NewLine}{stderr}".Trim();
        return process.ExitCode == 0;
    }
}   