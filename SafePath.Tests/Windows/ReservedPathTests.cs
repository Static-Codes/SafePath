using SafePath.Tests.Shared;
using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;
using static SafePath.Tests.Windows.Constants;

namespace SafePath.Tests.Windows;

/// <summary>
/// Audit H-03: _windowsBootDriveLetter uses root[1..], which for "C:\" yields ""
/// after TrimEnd, so the reserved entry is "\\localhost\$\Windows" instead of
/// "\\localhost\C$\Windows". No test in WindowsTests.cs used a UNC admin-share path.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ReservedPathTests
{


    [PlatformFact(TestPlatform.All)]
    public void IsReservedPath_Rejects_NUL_TERM()
    {
        var path = OperatingSystem.IsWindows() ? 
                     Path.Combine(SystemRoot, "Windows\0") : 
                     "/usr/bin\0";
                     
        Assert.Throws<ArgumentException>(() => IsReservedPath(path));
    }

    /// <summary>[Guard] The letter is derived from the first character of the root.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void WindowsBootDriveLetter_Is_A_Single_Letter()
    {
        Assert.Equal(1, WindowsBootDriveLetter.Length);
    }

    /// <summary>
    /// [Guard] The invariant that would have caught H-03 without needing a UNC test at all:
    /// every localhost entry must be "\\localhost\&lt;Letter&gt;$\...".
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Every_Localhost_Reserved_Entry_Has_A_Well_Formed_Admin_Share()
    {
        var entries = WindowsReservedPaths
            .Where(e => e.StartsWith(@"\\localhost\", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Single(entries);

        var remainder = entries[0][@"\\localhost\".Length..];
        Assert.Matches(@"^[A-Za-z]\$\\", remainder);   // "C$\Windows"
    }

    /// <summary>[Guard] Every non-UNC entry must actually live on the boot drive.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Every_Drive_Reserved_Entry_Lives_On_The_Boot_Drive()
    {
        foreach (var entry in WindowsReservedPaths
                 .Where(e => !e.StartsWith(@"\\", StringComparison.Ordinal)))
        {
            Assert.StartsWith(SystemRootPath, entry, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>[Guard] The literal case from the audit.</summary>
    [SkippableTheory]
    [InlineData(@"\\localhost\C$\Windows")]
    [InlineData(@"\\localhost\C$\Windows\System32")]
    [InlineData(@"\\localhost\C$\Windows\System32\drivers\etc\hosts")]
    [InlineData(@"\\localhost\C$\Program Files\Anything")]
    [InlineData(@"\\localhost\C$\ProgramData")]
    [InlineData(@"\\localhost\c$\windows")]                 // case-insensitive on NT
    [InlineData(@"\\localhost\C$\Windows/")]                // alt separator
    public void Admin_Share_Of_The_Boot_Drive_Is_Reserved(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows());
        path = path.Replace(@"\C$\", $@"\{WindowsBootDriveLetter}$\", StringComparison.OrdinalIgnoreCase);
        path = path.Replace("/C$/", $"/{WindowsBootDriveLetter}$/", StringComparison.OrdinalIgnoreCase);

        Assert.True(IsReservedPath(path), path);
    }

    /// <summary>[Guard] Negative side of the same fix.</summary>
    [SkippableTheory]
    [InlineData(@"\\localhost\D$\Windows")]                  // a different boot drive
    [InlineData(@"\\localhost\C$\Windowss")]                 // whole-segment matching
    [InlineData(@"\\localhost\C$\WindowsApps")]
    [InlineData(@"\\fileserver\C$\Windows")]                 // a remote host
    [InlineData(@"\\127.0.0.1\C$\Windows")]                  // see [Pin] below
    [InlineData(@"\\localhost\Windows")]
    public void Admin_Share_Non_Matches_Are_Not_Reserved(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows());
        if (path.StartsWith($@"\\localhost\{WindowsBootDriveLetter}$", StringComparison.OrdinalIgnoreCase)) { return; }
        Assert.False(IsReservedPath(path), path);
    }

    /// <summary>
    /// [Pin] Two gaps the audit calls out but the current list cannot cover.
    /// (a) The bare share "\\localhost\C$" is not reserved: IsReservedBySystem requires
    ///     equality or a "+ separator" prefix, and the list only holds "...\C$\Windows".
    /// (b) "\\127.0.0.1\C$\..." and "\\&lt;hostname&gt;\C$\..." are unhandled.
    /// Update these when the fix widens the matcher.
    /// </summary>
    [SkippableTheory]
    [InlineData(@"\\localhost\C$")]
    [InlineData(@"\\127.0.0.1\C$\Windows")]
    [InlineData(@"\\127.0.0.1\C$\Windows\System32")]
    [InlineData(@"\\FILESERV\C$\Windows")]
    public void Known_Admin_Share_Gaps_Are_Currently_Not_Reserved(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows());
        var p = path.Replace(@"\C$\", $@"\{WindowsBootDriveLetter}$\");
        Assert.False(IsReservedPath(p), p);
    }

    // ------------------------------------------------------------- L-07

    /// <summary>
    /// [Guard] L-07: CONOUT$ is missing from WindowsReservedDeviceNames. The existing
    /// theory passes only because GetFullPath rewrites a bare "CONOUT$" to "\\.\CONOUT$",
    /// which the device-namespace check then catches. These inputs are embedded segments,
    /// so they reach HasWindowsReservedDeviceName directly.
    /// </summary>
    [SkippableTheory]
    [InlineData(@"C:\work\CONOUT$")]
    [InlineData(@"C:\work\CONOUT$.txt")]
    [InlineData(@"C:\CONOUT$\work\file.txt")]
    [InlineData(@"\\?\C:\work\CONOUT$")]
    public void ConOut_Is_Reserved_As_An_Embedded_Segment(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows());
        Assert.True(IsReservedPath(path), path);
    }

    /// <summary>[Pin] Control: CONIN$ is in the set, so the same shapes already pass.</summary>
    [SkippableTheory]
    [InlineData(@"C:\work\CONIN$")]
    [InlineData(@"C:\work\CONIN$.txt")]
    public void ConIn_Is_Already_Reserved_As_An_Embedded_Segment(string path) {
        Skip.IfNot(OperatingSystem.IsWindows());
        Assert.True(IsReservedPath(path), path);
    }

    // ------------------------------------------------------------- L-08

    /// <summary>
    /// [Guard] L-08: Library.cs:216 normalises "Windows::$INDEX_ALLOCATION" only as an exact
    /// string. Any other ADS suffix should still resolve to the parent directory.
    /// </summary>
    [SkippableTheory]
    [InlineData(@"C:\Windows::$INDEX_ALLOCATION")]
    [InlineData(@"C:\Windows:$DATA")]
    [InlineData(@"C:\Windows:anything")]
    [InlineData(@"C:\Program Files::$bitmap")]
    public void Alternate_Data_Stream_Suffixes_Resolve_To_The_Parent(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows());
        
        var colon = path.IndexOf(':', 2); // skip drive letter
        var normalised = colon >= 0 ? path[..colon] : path;

        Assert.True(IsReservedPath(path), $"{path} -> {normalised}");
    }

    // ------------------------------------------------------- T-03 support

    /// <summary>
    /// [Pin] The reserved list is a stable contract; a new entry that is not covered by a
    /// test above should fail here so the author notices.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Reserved_Entry_Count_Is_Pinned()
    {
        var entries = WindowsReservedPaths;
        Assert.Equal(9, entries.Length);   // bump deliberately when the list changes
        Assert.Contains(entries, e => e.EndsWith("System Volume Information", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(entries, e => e.EndsWith("$Recycle.Bin", StringComparison.OrdinalIgnoreCase));
    }
}
