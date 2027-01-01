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

using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// These tests ensure that <see cref="ValidateParentsOfIdentity"> properly classifies a path whose parent directory is a symlink as <see cref="ValidationFlags.IsSymlink"/>.
/// </summary>
/// 
/// <remarks> Test methods that call <c>mklink</c>
/// 
/// Tests that create links skip themselves on Windows hosts without Developer Mode or elevation.
/// </summary>
public sealed class ParentSymlinkTests
{
    /// <summary>
    /// Creates the following file and link structure inside <paramref name="scratch"/>:
    /// <code>
    /// scratch/
    /// ├── real/
    /// │   ├── file.txt
    /// │   └── sub/
    /// │       └── file.txt
    /// └── linkdir -> real
    /// </code>
    /// </summary>
    private static (string Real, string Link) CreateSymlinkedDirectory(ScratchSpace scratch)
    {
        var real = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "real")).FullName;
        Directory.CreateDirectory(Path.Combine(real, "sub"));
        File.WriteAllText(Path.Combine(real, "file.txt"), "x");
        File.WriteAllText(Path.Combine(real, "sub", "file.txt"), "x");

        var link = Path.Combine(scratch.RootDirectory, "linkdir");
        LiveTests.CreateSymlink_Or_SkipCall(link, real, isDirectory: true);

        return (real, link);
    }

    /// <summary> 
    /// Ensures a file with a symlinked parent directory is identified as <see cref="ValidationFlags.IsFile"/> and <see cref="ValidationFlags.IsSymlink"/> 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validate_File_With_Symlinked_Parent_Is_File_And_Is_Symlink()
    {
        using var scratch = new ScratchSpace();
        var (real, link) = CreateSymlinkedDirectory(scratch);

        var viaLink = Path.Combine(link, "file.txt");
        var direct = Path.Combine(real, "file.txt");

        var result = Validate(viaLink, ValidationFlags.None);

        Assert.True(result.Identified.HasFlag(ValidationFlags.IsSymlink));
        Assert.True(result.Identified.HasFlag(ValidationFlags.IsFile));
        Assert.True(IsSymlink(viaLink));
        Assert.False(Validate(viaLink, ValidationFlags.IsNotSymlink).IsValid);
        Assert.True(Validate(viaLink, ValidationFlags.IsSymlink | ValidationFlags.IsFile).IsValid);

        // The same file reached without the link is clean.
        Assert.False(IsSymlink(direct));
        Assert.True(Validate(direct, ValidationFlags.IsFile | ValidationFlags.IsNotSymlink).IsValid);
    }

    /// <summary> Ensures <see cref="Validate"/> supports a symlinked grandparent (parent of a parent) up to a depth of 20. </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validate_File_With_Symlinked_Grandparent_Is_Symlink()
    {
        using var scratch = new ScratchSpace();
        var (_, symlink) = CreateSymlinkedDirectory(scratch);

        var nestedFile = symlink;
        for (int i = 0; i < 20; i++) { nestedFile = Path.Combine(nestedFile, $"p{i}"); }

        nestedFile = Path.Combine(nestedFile, "file.txt");

        var nestedFileResult = Validate(nestedFile, requested: ValidationFlags.None);

        var nestedFileIsSymlink = nestedFileResult.Identified.HasFlag(ValidationFlags.IsSymlink);

        Assert.True(IsSymlink(nestedFile));
        Assert.True(nestedFileIsSymlink);
    }

    /// <summary> Ensures <see cref="ValidatePathHandle"/> refuses to provide a handle for a file with a symlinked parent. </summary>
    [PlatformFact(TestPlatform.All)]
    public void ValidatePathHandle_Returns_No_Handle_For_A_File_With_Symlinked_Parent()
    {
        using var scratch = new ScratchSpace();
        var (_, symlink) = CreateSymlinkedDirectory(scratch);

        using var result = ValidatePathHandle(Path.Combine(symlink, "file.txt"), ValidationFlags.IsFile);

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);

        //
        Assert.Contains("symlink", result.Validation.FailureReason);
    }

    /// <summary> 
    /// Ensures <see cref="Validate"/> classifies a path that doesn't exist yet by its existing parents. <br/>
    /// This allows callers to validate paths before they are created. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validate_NonExistent_Child_Of_Symlinked_Parent_Is_Symlink()
    {
        using var scratch = new ScratchSpace();
        var (_, link) = CreateSymlinkedDirectory(scratch);

        var nonExistentFile = Path.Combine(link, "not-created-yet.txt");

        var validationResult = Validate(nonExistentFile, ValidationFlags.IsNotSymlink);

        Assert.True(IsSymlink(nonExistentFile));
        Assert.False(validationResult.IsValid);
    }

    /// <summary> Inverse test for <see cref="Validate_NonExistent_Child_Of_Symlinked_Parent_Is_Symlink"/>. </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validate_NonExistent_Child_Of_Non_Symlinked_Parent_Is_Not_Symlink()
    {
        using var scratch = new ScratchSpace();

        var nonExistentFile = Path.Combine(scratch.RootDirectory, "not-created-yet.txt");
        var flags = ValidationFlags.IsNotSymlink | ValidationFlags.IsNotFile;

        var validationResult = Validate(nonExistentFile, flags);

        Assert.False(IsSymlink(nonExistentFile));
        Assert.True(validationResult.IsValid);
    }

    /// <summary> 
    /// Ensures <see cref="Validate"/> classifies a symlinked directory as both 
    /// <see cref="ValidationFlags.IsDirectory"/> and 
    /// <see cref="ValidationFlags.IsSymlink"/>.   
    /// <br/><br/>
    /// This allows callers to validate paths before they are created. 
    /// </summary>
    [SkippableFact]
    public void Validate_Symlinked_Directory_Is_Symlink_And_Is_Directory()
    {
        using var scratch = new ScratchSpace();
        var (_, link) = CreateSymlinkedDirectory(scratch);
        
        var symlinkedDirectoryResult = Validate(link, ValidationFlags.IsSymlink | ValidationFlags.IsDirectory);

        var fileTest = Validate(link, ValidationFlags.IsFile);

        Assert.True(symlinkedDirectoryResult.IsValid);
        Assert.False(fileTest.IsValid);
    }

    /// <summary> Ensures <see cref="Validate"/> classifes a broken symlink as a symlink, but neither a file (on Unix) or a directory. </summary>
    [SkippableFact]
    public void Broken_Symlink_Is_A_Symlink_And_Not_A_Directory_Or_File()
    {
        using var scratch = new ScratchSpace();
        var brokenSymlinkPath = Path.Combine(scratch.RootDirectory, "broken-symlink");
        var nonExistentFile = Path.Combine(scratch.RootDirectory, "does-not-exist");

        LiveTests.CreateSymlink_Or_SkipCall(brokenSymlinkPath, nonExistentFile);

        var identified = Validate(brokenSymlinkPath, ValidationFlags.None).Identified;

        var brokenSymlinkIsSymlink = identified.HasFlag(ValidationFlags.IsSymlink);
        var brokenSymlinkIsDirectory = identified.HasFlag(ValidationFlags.IsDirectory);

        Assert.True(brokenSymlinkIsSymlink);
        Assert.False(brokenSymlinkIsDirectory);

        // Windows is skipped here, as any non-directory FileAttribute indicates a regular file, which leads to false positives.
        if (!OperatingSystem.IsWindows()) { 
            Assert.False(identified.HasFlag(ValidationFlags.IsFile)); 
        }
    }

    /// <summary> Ensures <see cref="Validate"/> does not throw an exception when passed a symlink loop [ directoryOne -> directoryTwo -> directoryOne ]. </summary>
    [SkippableFact]
    public void Validate_DoesNotThrow_On_SymlinkLoop()
    {
        using var scratch = new ScratchSpace();
        var directoryOne = Path.Combine(scratch.RootDirectory, "dir1");
        var directoryTwo = Path.Combine(scratch.RootDirectory, "dir2");

        LiveTests.CreateSymlink_Or_SkipCall(directoryOne, directoryTwo);
        LiveTests.CreateSymlink_Or_SkipCall(directoryTwo, directoryOne);

        var result = Validate(directoryOne, ValidationFlags.IsSymlink);

        Assert.True(result.IsValid, result.FailureReason);
        Assert.False(result.Identified.HasFlag(ValidationFlags.IsDirectory));
    }

    /// <summary> 
    /// Ensures <see cref="Validate"/> resolves the final target's type when passed a chain of symlinks (<c>first -> second -> file</c>). 
    /// </summary>
    [SkippableFact]
    public void Symlink_Chain_Resolves_Final_Target()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("final.txt");
        ArgumentException.ThrowIfNullOrEmpty(file);

        var second = Path.Combine(scratch.RootDirectory, "second");
        var first = Path.Combine(scratch.RootDirectory, "first");

        LiveTests.CreateSymlink_Or_SkipCall(second, file);
        LiveTests.CreateSymlink_Or_SkipCall(first, second);

        Assert.True(Validate(first, ValidationFlags.IsSymlink | ValidationFlags.IsFile).IsValid);
    }

    /// <summary> 
    /// Ensures <see cref="Validate"/> classifies a non-existent child segment after a file as <see cref="ValidationFlags.IsNotFile"/> and <see cref="ValidationFlags.IsNotSymlink"/>.
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void Child_Segment_After_File_Is_Not_Failure_And_Is_Not_File_Or_Symlink()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");
        ArgumentException.ThrowIfNullOrEmpty(file);

        var childSegment = Path.Combine(file, "child");
        var flags = ValidationFlags.IsNotFile | ValidationFlags.IsNotSymlink;

        var result = Validate(childSegment, flags);

        Assert.True(result.IsValid, result.FailureReason);
    }

    /// <summary> Ensures that an unsearchable parent directory is rejected and its handle is closed. </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void Validate_Rejects_Unsearchable_Parent_And_Closes_Handle()
    {
        using var scratch = new ScratchSpace();
        var lockedDirectory = Path.Combine(scratch.RootDirectory, "locked");
        var locked = scratch.CreateDirectory(lockedDirectory, UnixFileMode.None);

        ArgumentException.ThrowIfNullOrEmpty(locked);

        var child = Path.Combine(locked, "child.txt");

        scratch.CreateFile(fileName: child, content: "x");

        try
        {
            // A root user ignores mode bits, so if the unit tests are ran via sudo, these tests will fail.
            Skip.If(
                condition: CanEnumerate(locked), 
                reason: $"{nameof(Validate_Rejects_Unsearchable_Parent_And_Closes_Handle)} cannot be ran using sudo."
            );

            var path = Path.Combine(locked, "child.txt");
            var result = Validate(path, ValidationFlags.IsNotSymlink);

            Assert.False(result.IsValid);
            Assert.Contains("Exit code: 13", result.FailureReason);
            Assert.Throws<UnauthorizedAccessException>(() => IsSymlink(path));

            using var open = ValidatePathHandle(path, ValidationFlags.None);
            Assert.Null(open.Handle);
        }

        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary> Determines whether or not the provided <paramref name="directory"/> is enumerable. </summary>
    /// <param name="directory">The path to use for determination.</param>
    /// <returns><c>true</c> if the directory is enumerable, otherwise <c>false</c></returns>
    private static bool CanEnumerate(string directory)
    {
        try { 
            Directory.GetFileSystemEntries(directory); 
            return true; 
        }
        catch (Exception) { return false; }
    }
}
