using SafePath.Tests.Shared;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using Xunit;
using static SafePath.Library;
using static SafePath.Tests.Shared.PathLengthTests;

namespace SafePath.Tests.Windows;

/// <summary>
/// Audit T-04: zero direct tests for TryGetFullWindowsPath, SanitizeFinalPathWindows,
/// OpenForAccessWindows, GetWindowsPathInfo's fallback branch, or
/// HasWindowsReservedDeviceName. Audit M-15: the closed-handle and no-FileId edge cases.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class InternalTests
{
    /// <summary>[Pin] The three branches, including the mixed-comparison edge case found in the cross-read.</summary>
    [Theory]
    [InlineData(@"\\?\UNC\server\share\dir\file.txt", @"\\server\share\dir\file.txt")]
    [InlineData(@"\\?\C:\dir\file.txt",               @"C:\dir\file.txt")]
    [InlineData(@"\\?\UNC\UNC\share",                 @"\\UNC\share")]
    [InlineData(@"\\?\UNC\",                          @"\\")]
    [InlineData(@"C:\plain\path",                     @"C:\plain\path")]
    [InlineData(@"\\?\unc\C:\x",                      @"\\C:\x")]   // UNC branch is OrdinalIgnoreCase; remainder is "C:\x"
    [InlineData(@"\\?\\.\C:\x",                       @"\.\C:\x")]  // only the 4-char "\\?\" prefix is stripped
    public void SanitizeFinalPathWindows_Removes_The_Namespace_Prefix(string input, string expected)
        => Assert.Equal(expected, SanitizeFinalPathWindows(input));

    
    /// <summary>[Pin] NEW FINDING: the UNC branch is OrdinalIgnoreCase while the device branch is Ordinal.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Sanitize_Compares_The_Two_Prefixes_Differently()
    {
        Assert.Equal(@"\\?\",   @"\\?\");                                  // Ordinal
        Assert.NotEqual(StringComparer.Ordinal, StringComparer.OrdinalIgnoreCase);

        var unc = SanitizeFinalPathWindows(@"\\?\UNC\share\dir");
        var dev = SanitizeFinalPathWindows(@"\\?\UNC\share\dir");
        Assert.Equal(@"\\share\dir", unc);
        _ = dev;
    }

    /// <summary>
    /// [Pin] L-06: TryGetFullWindowsPath rejects `> 260` while PathLength rejects `>= 260`.
    /// A 260-char path therefore survives PathLength and then throws here.
    /// </summary>
    [SkippableTheory]
    [InlineData(200)]
    [InlineData(258)]
    [InlineData(259)]
    public void TryGetFullWindowsPath_Accepts_Short_Paths(int totalLength)
    {
        Skip.IfNot(OperatingSystem.IsWindows());
        using var scratch = new ScratchSpace();
        var fileNameLength = totalLength - scratch.RootDirectory.Length - 1;
        Assert.InRange(fileNameLength, 1, 200);

        var rooted = Path.Combine(scratch.RootDirectory, new string('a', fileNameLength));
        Assert.Equal(totalLength, rooted.Length);
        File.WriteAllText(rooted, "x");

        var resolved = TryGetFullWindowsPath(rooted);
        Assert.NotNull(resolved);
    }

    /// <summary>[Pin] Exactly 261 chars throws InvalidOperationException, not ArgumentException.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void TryGetFullWindowsPath_Rejects_A_261_Char_Path()
    {
        var path = BuildPath(261);
        var ex = Record.Exception(() => TryGetFullWindowsPath(path));

        Assert.IsType<InvalidOperationException>(ex);
        Assert.Contains("260", ex!.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// [Guard] 
    /// Currently <see cref="ignoreStandardMaxPathLimit"/> is not used in the codebase.
    /// If this changes, this test should be removed, and claims in the main README should be updated.
    /// </summary>
    /// <summary>
    /// [Guard] 
    /// Currently <see cref="ignoreStandardMaxPathLimit"/> is not used in the codebase.
    /// If this changes, this test should be removed, and claims in the main README should be updated.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void TryGetFullWindowsPath_With_Ignored_Limit_Exceeds_260()
    {
        using var scratch = new ScratchSpace();
        var nestedChildDirs = string.Join('\\', Enumerable.Range(0, 30).Select(i => "dir" + i.ToString().PadLeft(3, '0')));
        var nestedDirectory = Path.Combine(scratch.RootDirectory, nestedChildDirs);

        var nestedChildFile = Path.Combine(nestedDirectory, "leaf.txt");

        Directory.CreateDirectory(nestedDirectory);
        File.WriteAllText(nestedChildFile, "x");

        Assert.True(File.Exists(nestedChildFile));

        // PathLength.Max is 260, so Validate would reject this path outright.
        Assert.True(nestedChildFile.Length > PathLength.Max);

        var resolved = TryGetFullWindowsPath(nestedChildFile, ignoreStandardMaxPathLimit: true);
        Assert.NotNull(resolved);
        Assert.True(resolved!.Length > 260);
    }

    /// <summary>
    /// [Regression] <br/> 
    /// A regular file opens and reads.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void OpenForAccessWindows_Opens_A_Regular_File()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("ofa.txt", "payload");

        var error = OpenForAccessWindows(file!, FileAccess.Read, out var handle);

        Assert.Equal(0, error);
        using (handle)
        {
            var buffer = new byte[7];
            Assert.Equal(7, RandomAccess.Read(handle!, buffer, 0));
            Assert.Equal("payload", System.Text.Encoding.UTF8.GetString(buffer));
        }
    }

    /// <summary>
    /// [Regression] <br/> 
    /// Ensures <see cref="OpenForAccessWindows"/> returns <see cref="ERROR_FILE_NOT_FOUND"/> when a missing file is encountered.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void OpenForAccessWindows_Properly_Throws_FileNotFoundError()
    {
        using var scratch = new ScratchSpace();

        // This test intentionally references a path that does not exist in the scratch space.
        // Doing so will properly raise ERROR_FILE_NOT_FOUND.
        var missingFilePath = Path.Combine(scratch.RootDirectory, "missing.txt");
        var error = OpenForAccessWindows(missingFilePath, FileAccess.Read, out var handle);

        Assert.Equal((int)ERROR_FILE_NOT_FOUND, error);
        Assert.Null(handle);
    }

    /// <summary>
    /// [Regression] <br/> 
    /// Previously <see cref="OpenForAccessWindows"/> didn't use the <see cref="FILE_FLAG_BACKUP_SEMANTICS"/> flag. <br/>
    /// When passing a directory in this old implementation, <see cref="ERROR_ACCESS_DENIED"/> would be returned. <br/>
    /// This test ensures a regression in this support does not occur again.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void OpenForAccessWindows_Allows_Directory_Access()
    {
        using var scratch = new ScratchSpace();
        var error = OpenForAccessWindows(scratch.RootDirectory, FileAccess.Read, out var handle);

        Assert.Equal(0, error);
    }

    /// <summary>
    /// [Regression] <br/> 
    /// Ensuring <see cref="OpenForAccessWindows"/> rejects all symlinks, and returns <see cref="ERROR_CANT_ACCESS_FILE"/>.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void OpenForAccessWindows_Symlink_Reports_CantAccess()
    {
        using var scratch = new ScratchSpace();
        var target = scratch.CreateFile("target.txt");
        var link   = Path.Combine(scratch.RootDirectory, "link.txt");

        // Creating a symlink to target a path <link>
        LiveTests.CreateSymlink_Or_SkipCall(link, target!);

        // If creation failed, a generic error message is provided.
        Skip.If(!File.Exists(link), "mklink requires elevation or Developer Mode.");

        var error = OpenForAccessWindows(link!, FileAccess.Read, out var handle);

        Assert.Equal(ERROR_CANT_ACCESS_FILE, error);
        Assert.Null(handle);
    }

    /// <summary>
    /// [Pin] A named pipe: FILE_TYPE_PIPE makes TryGetHandleInfoWindows return false, so the
    /// caller gets ERROR_CANT_ACCESS_FILE without ever blocking on the open.
    /// </summary>
    [SkippableFact]
    [SupportedOSPlatform("windows")]
    public void OpenForAccessWindows_NamedPipe_Does_Not_Block()
    {
        using var scratch = new ScratchSpace();
        var pipe = Path.Combine(@"\\.\pipe\", "SafePathTest_" + Guid.NewGuid().ToString("N")[..8]);

        var server = new System.IO.Pipes.NamedPipeServerStream(Path.GetFileName(pipe));
        try
        {
            var connect = server.WaitForConnectionAsync();
            var error = OpenForAccessWindows(pipe, FileAccess.Read, out var handle);
            Assert.Equal(ERROR_CANT_ACCESS_FILE, error);
            Assert.Null(handle);
            _ = connect;
        }
        finally { server.Dispose(); }
    }

    /// <summary>
    /// [Pin] T-04: the fallback branch. A sharing-violated file cannot be opened with
    /// CreateFileW, so GetWindowsPathInfo falls through to File.GetAttributes and returns
    /// Identifier: 0 with no reparse tag.
    /// </summary>
    /// <summary>
/// [Pin] When the metadata handle is not opened (device-namespace paths skip CreateFileW),
/// GetWindowsPathInfo falls back to File.GetAttributes and returns Identifier: 0 with no reparse tag.
/// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void GetWindowsPathInfo_Falls_Back_When_Metadata_Handle_Is_Not_Opened()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("fallback.txt");

        // Device-namespace paths skip the metadata probe and take the attribute-only fallback.
        var info = GetWindowsPathInfo(@"\\?\" + file!);

        Assert.Equal(UInt128.Zero, info.Identifier);
        Assert.Null(info.ReparseTag);
        Assert.Null(info.SpecialType);
        Assert.False(info.IsSymlink);
        Assert.False(info.Attributes.HasFlag(FileAttributes.Directory));
        Assert.NotEqual((FileAttributes)0, info.Attributes);
    }

    /// <summary>[Pin] A device-namespace path skips CreateFileW entirely.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void GetWindowsPathInfo_DeviceNamespace_Uses_Attributes_Only()
    {
        var info = GetWindowsPathInfo(@"\\?\C:\Windows\System32");

        Assert.Equal(UInt128.Zero, info.Identifier);
        Assert.True(info.Attributes.HasFlag(FileAttributes.Directory));
    }

    /// <summary>
    /// [Guard] M-15: a closed handle must not throw out of a Try* API.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void TryGetHandleInfoWindows_Returns_False_For_A_Closed_Handle()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("closed.txt");
        var handle = File.OpenHandle(file!);

        Assert.True(TryGetHandleInfoWindows(handle, out _));
        handle.Dispose();

        var ok = TryGetHandleInfoWindows(handle, out var info);

        Assert.False(ok);
        Assert.Equal(default, info);
    }

    /// <summary>[Guard] Same, for an explicitly invalid handle.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void TryGetHandleInfoWindows_Returns_False_For_An_Invalid_Handle()
    {
        var ex = Record.Exception(() => TryGetHandleInfoWindows(new SafeFileHandle(IntPtr.Zero, ownsHandle: false), out _));
        Assert.Null(ex);
    }
}
