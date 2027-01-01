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

using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary> Assertions that run against the real file system. Each platform suite calls these from its own gated facts. </summary>
public static class LiveTests
{
    /// <summary> Ensures a regular file created inside of <see cref="ScratchSpace.RootDirectory"/> is properly classified as a regular file, that is not a link, and is not reserved. </summary>
    /// <remarks> This prevents a documented regression from returning in future commits. <br/>
    /// Reference: https://github.com/Static-Codes/SafePath/commit/4be1924917743dc9a4d78ac2cd2c23320a3696cf
    /// </remarks>
    public static void ScratchSpace_Files_Are_ProperlyClassified()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("reg.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);
        Assert.Equal(OperatingSystem.IsWindows() ? UnixFileType.None : UnixFileType.RegularFile, GetUnixFileType(file));
        
        var flags = ValidationFlags.IsFile | ValidationFlags.IsNotSymlink | ValidationFlags.IsNotReserved;
        var result = Validate(file, flags);
        Assert.True(result.IsValid, result.FailureReason);
    }

    /// <summary> Validates that a created <see cref="ScratchSpace"/> properly identifies as directory.</summary> 
    /// <remarks> This prevents a documented regression from returning in future commits. <br/>
    /// Reference: https://github.com/Static-Codes/SafePath/commit/4be1924917743dc9a4d78ac2cd2c23320a3696cf
    /// </remarks>
    public static void ScratchSpace_Is_UserWritable()
    {
        using var scratch = new ScratchSpace();
        var flags = ValidationFlags.IsDirectory | ValidationFlags.IsNotFile | ValidationFlags.IsNotReserved;
        var result = Validate(scratch.RootDirectory, flags);
        Assert.True(result.IsValid, result.FailureReason);
    }

    /// <summary> 
    /// Ensures a file that was created inside of <see cref="ScratchSpace.RootDirectory"/> then symlinked with <see cref="File.CreateSymbolicLink"/> is properly classified as a symlink, that is not within a reserved directory. </summary>
    /// <remarks> This prevents a documented regression from returning in future commits. <br/>
    /// Reference: https://github.com/Static-Codes/SafePath/commit/4be1924917743dc9a4d78ac2cd2c23320a3696cf
    /// </remarks>
    public static void Symlinks_Are_ProperlyClassified()
    {
        using var scratch = new ScratchSpace();
        var target = scratch.CreateFile("target.txt");

        ArgumentException.ThrowIfNullOrEmpty(target);

        var symlink = Path.Combine(scratch.RootDirectory, "link.txt");


        CreateSymlink_Or_SkipCall(symlink, target);

        Assert.Equal(OperatingSystem.IsWindows() ? UnixFileType.None : UnixFileType.Symlink, GetUnixFileType(symlink));
        Assert.True(IsSymlink(symlink));
        Assert.False(IsSymlink(target));

        var flags = ValidationFlags.IsSymlink | ValidationFlags.IsFile | ValidationFlags.IsNotReserved;

        var result = Validate(symlink, flags);
        Assert.True(result.IsValid, result.FailureReason);
    }

    /// <summary> Despite <c>/dev/null</c> being used as a pipe for stdout, it is a character device. <br/>
    /// This test ensures that both <c>IsBlockDevice</c> and <c>IsReservedPath</c> return true for this edge case. </summary>
    [UnsupportedOSPlatform("windows")]
    public static void DevNull_Is_A_CharacterDevice()
    {
        Assert.Equal(UnixFileType.CharacterDevice, GetUnixFileType("/dev/null"));
        Assert.True(IsBlockDevice("/dev/null"));
        Assert.True(IsReservedPath("/dev/null"));
    }

    /// <summary> 
    /// Ensures that a named pipe is classified properly, and <see cref="ValidatePathHandle"/> rejects it to avoid call blocks. 
    /// </summary>
    [SupportedOSPlatform("osx")]
    [SupportedOSPlatform("freebsd")]
    [SupportedOSPlatform("linux")]
    public static void NamedPipe_Is_ProperlyClassified()
    {
        using var scratch = new ScratchSpace();
        var pipe = scratch.CreateNamedPipeUnix("pipe");

        Assert.Equal(UnixFileType.Fifo, GetUnixFileType(pipe));
        Assert.True(IsPipe(pipe));

        using var result = ValidatePathHandle(pipe, ValidationFlags.IsPipe);

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("regular", result.Validation.FailureReason);
    }

    /// <summary> 
    /// A non-existent path is still valid input, since SafePath strives to offer pre-write path classification and validation. <br/>
    /// Developers are to handle invalid results, therefore non-existent paths should not classify as erroneous. 
    /// </summary>
    public static void NonExistentPath_Is_StillValid()
    {
        using var scratch = new ScratchSpace();
        var missing = Path.Combine(scratch.RootDirectory, "nope.txt");

        Assert.Equal(UnixFileType.None, GetUnixFileType(missing));
        Assert.True(Validate(missing, ValidationFlags.IsNotFile | ValidationFlags.IsNotDirectory).IsValid);
        Assert.False(Validate(missing, ValidationFlags.IsFile).IsValid);
    }

    /// <summary> SafePath needs to ensure that <see cref="ValidatePathHandle"/> always returns a usable handle to the validated file. </summary>
    public static void ValidatePathHandle_Returns_Usable_Handle()
    {
        using var scratch = new ScratchSpace();

        var content = "this should be a usable handle";
        var file = scratch.CreateFile("file.txt", content);

        ArgumentException.ThrowIfNullOrEmpty(file);

        var flags = ValidationFlags.IsFile | ValidationFlags.IsNotSymlink;
        using var result = ValidatePathHandle(file, flags);

        Assert.True(result.Validation.IsValid, result.Validation.FailureReason);
        Assert.NotNull(result.Handle);

        var buffer = new byte[content.Length];
        var read = RandomAccess.Read(result.Handle!, buffer, 0);

        Assert.Equal(content.Length, read);
        Assert.Equal(content, Encoding.UTF8.GetString(buffer));
    }

    /// <summary> 
    /// SafePath needs to ensure that <see cref="ValidatePathHandle"/> always refuses symlinks, so a modified path is rejected (see remarks)
    /// </summary>
    /// <remarks> In v0.1.0.0-prerelease, there were several TOCTOU vulnerabilities. <br/>
    /// This test ensures a path that was originally a file, but was modified to be a symlink, returns no handle. 
    /// </remarks>
    public static void ValidatePathHandle_Refuses_A_Symlink()
    {
        using var scratch = new ScratchSpace();

        // The unmodified file.
        var originalFile = scratch.CreateFile("originalFile.txt");

        ArgumentException.ThrowIfNullOrEmpty(originalFile);

        // Creating a symlink to the unmodified file.
        var link = Path.Combine(scratch.RootDirectory, "link.txt");

        CreateSymlink_Or_SkipCall(link, originalFile);

        using var result = ValidatePathHandle(link, ValidationFlags.None);

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("found a symlink", result.Validation.FailureReason);
    }

    /// <summary> On every Unix-like machine, <c>/usr/bin</c> must report as a reserved system directory. </summary>
    public static void UserBinaryDirectory_Is_ReservedDirectory_Unix()
    {
        var result = Validate("/usr/bin", ValidationFlags.IsDirectory | ValidationFlags.IsReserved);
        Assert.True(result.IsValid, result.FailureReason);
    }


    /// <summary> Unix file systems are case-sensitive, so <c>/ETC</c> must not resolve to <c>/etc</c> and must not be reserved. </summary>
    public static void ReservedPaths_Are_CaseSensitive_Unix()
    {
        Assert.True(IsReservedPath("/etc/hosts"));
        Assert.False(IsReservedPath("/ETC/hosts"));
    }

    /// <summary>
    /// Creates a symlink <paramref name="link"/> to <paramref name="target"/> or skips the test method (see remarks). <br/>
    /// </summary>
    /// <param name="link">The path of the symlink to create.</param>
    /// <param name="target">The target of the symlink; it does not have to exist on disk.</param>
    /// <param name="isDirectory">
    /// <c>true</c> to create a Windows Junction, skipped if on Unix machines.
    /// </param>
    /// <remarks>
    /// A test method is only skipped on a Windows host, that does not have UAC elevation. <br/><br/>
    /// <b>Rationale:</b><br/>
    /// Windows requires UAC elevation to make calls to <c>mklink</c>, which is used in both <see cref="Directory.CreateSymbolicLink"/> and <see cref="File.CreateSymbolicLink"/>.
    /// </remarks>    
    public static void CreateSymlink_Or_SkipCall(string link, string target, bool isDirectory = false)
    {
        try
        {
            if (isDirectory) { Directory.CreateSymbolicLink(link, target); }
            else { File.CreateSymbolicLink(link, target); }
        }
        catch (Exception ex) when (OperatingSystem.IsWindows() && ex is IOException or UnauthorizedAccessException)
        {
            Skip.If(
                condition: true, 
                reason: $"Creating symlinks on Windows requires UAC elevation, please rerun this tests: {ex.Message}"
            );
        }
    }

    /// <summary>
    /// Creates a file and opens it using <see cref="ValidatePathHandle"/> to retrieve its handle.
    /// <br/>
    /// The handle is then passed to <see href="FStatManaged"/> to make the following assertions:
    /// <list type="bullet">
    /// <item>The <c>fstat(2)/lstat(2)</c> call returned an exit code of <c>0</c>.</item>
    /// <item>The inode decoded from the <see cref="Stat"/> struct is NOT <c>0</c> </item>
    /// </list>
    /// <br/>
    /// Finally, the file created at the very beginning of this test is passed to <see cref="StatManaged"/>. <br/>
    /// The inode values from <see cref="FStatManaged"/> and <see cref="StatManaged"/> are compared to verify SafePath supports for the current host.
    /// </summary>
    /// <remarks>
    /// This test applies to Unix-like machines only.
    /// </remarks>
    [UnsupportedOSPlatform("windows")]
    public static void LStatInode_Matches_StatInode_Unix()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("inode.test");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var result = ValidatePathHandle(file, ValidationFlags.IsFile);

        using var handle = result.Handle;

        ArgumentNullException.ThrowIfNull(handle);

        // Asserting the fstat(2)/lstat(2) call exits with a 0 status code.
        Assert.Equal(0, FStatManaged(handle, out var st));

        // Asserting the inode decoded from the stat buffer does not equal 0.
        Assert.NotEqual(0x0UL, st.st_ino);

        var statManagedInodeValue = StatManaged(file);
        
        Skip.If(
            condition: statManagedInodeValue is null, 
            reason: "No usable stat(1) binary was found on the current host."
        );

        Assert.Equal(statManagedInodeValue.Value, st.st_ino);
    }

    /// <summary> 
    /// Creates and executes a managed process with <c>stat(1)</c> to verify <see cref="FStatManaged"/> properly marshals <c>fstat(2)/lstat(2)</c> calls.
    /// </summary>
    /// <remarks>
    /// Linux: <c>stat -c %i</c><br/>
    /// Unix-Like: <c>stat -f %i</c>
    /// </remarks>
    private static ulong? StatManaged(string path)
    {
        foreach (var flag in new[] { "-c", "-f" })
        {
            try
            {
                var psi = new ProcessStartInfo("stat")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };
                psi.ArgumentList.Add(flag);
                psi.ArgumentList.Add("%i");
                psi.ArgumentList.Add(path);

                using var process = Process.Start(psi);
                if (process is null) { continue; }

                var output = process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode == 0 && ulong.TryParse(output.Trim(), out var inode)) { return inode; }
            }
            catch (Exception) { return null; }
        }

        return null;
    }
}
