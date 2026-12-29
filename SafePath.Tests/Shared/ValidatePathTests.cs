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
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary> 
/// These tests handle input validation/rejection (<see cref="ValidatePathHandle"/>), and flag evaluation/classification (<see cref="Validate"/>). <br/>
/// Called by every supported <see cref="TestPlatform"/>. 
/// </summary>
public partial class ValidatePathHandleTests
{
    /// <summary> 
    /// Ensures that a normal (regular) file, is classified as <see cref="IsFile"/> and a handle is returned for a validated regular file.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void RegularFile_Is_ProperlyClassified_And_Returns_Usable_Handle()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("regular-file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile | ValidationFlags.IsNotSymlink);

        Assert.True(result.Validation.IsValid, result.Validation.FailureReason);
        Assert.NotNull(result.Handle);
        Assert.False(result.Handle!.IsInvalid);
    }

    /// <summary> 
    /// Ensures <see cref="ValidatePathHandle"/> doesn't return a handle for a file that doesn't exist on disk, and an acceptable error message is provided.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void NonExistentPath_Returns_No_Handle()
    {
        using var scratch = new ScratchSpace();

        var path = Path.Combine(scratch.RootDirectory, "non-existent-path.txt");
        var flags = ValidationFlags.None;

        using var result = ValidatePathHandle(path, flags);

        Assert.Null(result.Handle);
        Assert.Equal("the path does not exist", result.Validation.FailureReason);
    }

    /// <summary> Ensures <see cref="ValidatePathHandle"/> doesn't return a handle for a directory. </summary>
    [PlatformFact(TestPlatform.All)]
    public void Directory_Returns_No_Handle()
    {
        using var scratch = new ScratchSpace();

        using var result = ValidatePathHandle(scratch.RootDirectory, ValidationFlags.IsDirectory);

        Assert.Null(result.Handle);

        // Ensuring the failure reason informs the user only regular files may have their handle validated.
        Assert.Contains("regular", result.Validation.FailureReason);
    }

    /// <summary> 
    /// Ensures a <see cref="ValidatePathHandle"/> call is rejected when the identified <see cref="ValidationFlags"/> conflict with requested ones. 
    /// </summary>
    /// <remarks> This also ensures the resulting handle is declared as invalid. </remarks>
    [PlatformFact(TestPlatform.All)]
    public void Contradicting_Flags_Are_Rejected_And_Return_No_Handle()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var flags = ValidationFlags.IsDirectory;

        using var result = ValidatePathHandle(file, flags);

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);

        var contradictingFlags = ValidationFlags.IsFile | ValidationFlags.IsNotFile;

        Assert.Throws<InvalidCastException>(() => Validate(file, contradictingFlags));
    }

    /// <summary> Ensuring a path that contains a NUL term is rejected, this prevents path trunacation during UTF-8/UTF-16 marshalling. </summary>
    [PlatformFact(TestPlatform.All)]
    public void Path_Containing_NullTerminator_Is_Rejected()
    {
        Assert.Throws<ArgumentException>(() => Validate("/tmp/safe\0/../../etc/passwd", ValidationFlags.None));
        Assert.Throws<ArgumentException>(() => ValidatePathHandle("a\0b", ValidationFlags.None));
    }


    /// <summary> 
    /// Ensures both <see cref="Validate"/> and <see cref="ValidatePathHandle"/> exit without exceptions when <see cref="ValidationFlags.None"/> is passed.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validation_With_No_Flags_Does_Not_Fail()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var flags = ValidationFlags.None;

        var pathResult = Validate(file, flags);
        using var handleResult = ValidatePathHandle(file, flags);

        Assert.True(pathResult.IsValid);
        Assert.True(handleResult.Validation.IsValid);
    }

    /// <summary> 
    /// Ensures that calls to <see cref="Validate"/> return <see cref="ValidationFlags.IsFile"/> and <see cref="ValidationFlags.IsDirectory"/> for a file and directory respectively. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void File_And_Directory_Flags_Do_Not_Collide()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var fileResult = Validate(file, ValidationFlags.None);
        var directoryResult = Validate(scratch.RootDirectory, ValidationFlags.None);

        Assert.True(fileResult.Identified.HasFlag(ValidationFlags.IsFile));
        Assert.False(fileResult.Identified.HasFlag(ValidationFlags.IsDirectory));
        Assert.True(directoryResult.Identified.HasFlag(ValidationFlags.IsDirectory));
        Assert.False(directoryResult.Identified.HasFlag(ValidationFlags.IsFile));
    }

    /// <summary> 
    /// Ensures a returned <see cref="PathValidationResult.FullPath"/> properly reflect the absolute form of the provided path. 
    /// </summary>
    /// <remarks> This also ensures that double-dot segment support does not experience a regression.
    [PlatformFact(TestPlatform.All)]
    public void PathValidationResult_Properly_Reflects_FullPath()
    {
        using var scratch = new ScratchSpace();
        var fileName = "file.txt";

        var filePath = scratch.CreateFile(fileName);
        var flags = ValidationFlags.IsFile;

        ArgumentException.ThrowIfNullOrEmpty(filePath);

        // Ensuring a relative path using a double-dot segment is properly resolved to it's absolute path.
        var relativePathWithDotSegment = Path.Combine(scratch.RootDirectory, "some-directory-that-doesnt-exist", "..", "file.txt");

        var validationResult = Validate(relativePathWithDotSegment, flags);

        Assert.Equal(filePath, validationResult.FullPath);
    }

    /// <summary> Creates a <see cref="PathIdentity"/> using the provided <paramref name="st"/> and <paramref name="fullPath"/> </summary>
    /// <remarks> 
    /// <see cref="SafeFileHandleMatchesFullPath"/> uses this for determination, see comments there for more information. 
    /// </remarks>
    /// <param name="st">The decoded <see cref="Stat"/> struct returned from a call to any of the following: <br/>
    /// <list type="bullet">
    ///     <item><see cref="LStatManaged"/></item>
    ///     <item><see cref="FStatManaged"/></item>
    ///     <item><see cref="StatxNativeLinux"/></item>
    /// </list>
    /// </param>
    /// <param name="fullPath">The absolute path resolved by <see cref="TryGetFullPath"/> and sent to any of the following: <br/>
    /// <list type="bullet">
    ///     <item><see cref="LStatManaged"/></item>
    ///     <item><see cref="FStatManaged"/></item>
    ///     <item><see cref="StatxNativeLinux"/></item>
    /// </list>
    /// </param> 
    /// <returns>A <see cref="PathIdentity"/> describing a regular file.</returns>
    private static PathIdentity IdentityOf(Stat st, string? fullPath) => new(
        FullPath: fullPath, 
        Exists: true, 
        FileType: UnixFileType.RegularFile, 
        IsDirectory: false, 
        IsSymlink: false, 
        Dev: st.st_dev, 
        Ino: st.st_ino, 
        FailureReason: null
    );

    /// <summary> 
    /// Ensures <see cref="Validate"/> and <see cref="ValidatePathHandle"/> return identical <see cref="PathValidationResult"/>(s) using the same path. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validate_And_ValidatePathHandle_Are_Identical_Using_Same_Path()
    {
        using var scratch = new ScratchSpace();

        var file = scratch.CreateFile("file.txt");
        var flags = ValidationFlags.IsFile | ValidationFlags.IsNotSymlink;

        ArgumentException.ThrowIfNullOrEmpty(file);

        var expected = Validate(file, flags);
        using var actual = ValidatePathHandle(file, flags);

        Assert.Equal(expected, actual.Validation);
    }

    /// <summary> 
    /// Ensures both <see cref="Validate"/> and <see cref="ValidatePathHandle"/> reject requested flags that does not apply to a given path.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void Validate_And_ValidatePathHandle_Both_Reject_NonApplicable_Flags()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");
        var fileNotOnDisk = Path.Combine(scratch.RootDirectory, "non-existent-file.txt");

        foreach (var (path, flags) in new[] { 
            (file, ValidationFlags.IsDirectory), 
            (fileNotOnDisk, ValidationFlags.IsFile) 
        })
        {
            ArgumentException.ThrowIfNullOrEmpty(path);
            
            var expected = Validate(path, flags);
            using var actual = ValidatePathHandle(path, flags);

            Assert.Null(actual.Handle);
            Assert.Equal(expected, actual.Validation);
        }
    }

    /// <summary> 
    /// Ensures both <see cref="Validate"/> and <see cref="ValidatePathHandle"/> reject subscript characters at the request of the caller on Windows hosts.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Subscript_Characters_Are_Rejected_Upon_Callers_Request_Windows()
    {
        var failingPath = "a\u00B2b";
        var flags = ValidationFlags.None;

        Assert.Throws<ArgumentException>(() => Validate(failingPath, flags, rejectSubAndSuperscriptChars: true));
        Assert.Throws<ArgumentException>(() => ValidatePathHandle(failingPath, flags, rejectSubAndSuperscriptChars: true));
    }

    /// <summary> 
    /// Ensures both <see cref="Validate"/> and <see cref="ValidatePathHandle"/> ignore the <c>rejectSubAndSuperscriptChars</c> flag on Unix-like and Linux hosts.
    /// </summary>
    [PlatformFact(TestPlatform.FreeBSD | TestPlatform.MacOS | TestPlatform.Linux)]
    public void Subscript_Characters_Are_Not_Rejected_Upon_Callers_Request_Unix()
    {
        using var scratch = new ScratchSpace();
        var path = scratch.CreateFile("a⁰.txt");

        ArgumentNullException.ThrowIfNull(path);

        var flags = ValidationFlags.None;

        Assert.True(Validate(path, flags, rejectSubAndSuperscriptChars: true).IsValid);
        Assert.True(ValidatePathHandle(path, flags, rejectSubAndSuperscriptChars: true).Validation.IsValid);
    }

    /// <summary> 
    /// Ensures <see cref="ValidatedHandleResult.Handle"/> honors the requested <see cref="FileAccess"/>, and no truncation is observed. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void ValidatePathHandle_Honors_Requested_WriteAccess()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile(
            fileName: "regular-file.txt", 
            content: "hello-2-random-access"
        );

        ArgumentException.ThrowIfNullOrEmpty(file);

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile, FileAccess.Write);
    
        Assert.True(
            condition: result.Validation.IsValid, 
            userMessage: result.Validation.FailureReason
        );

        // TIL: There's a managed API for writing directly to a given offset of a SafePathHandle.
        RandomAccess.Write(result.Handle!, "goodbye"u8, 0);

        result.Dispose();
        

        Assert.Equal("goodbye-random-access", File.ReadAllText(file));
    }

    /// <summary> 
    /// Ensuring repeated calls to <see cref="ValidatedHandleResult.Dispose"/> are harmless, and the handle was properly closed. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void ValidatePathHandle_Dispose_DoesNot_Throw_If_Called_Repeatedly()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var result = ValidatePathHandle(file, ValidationFlags.IsFile);
        
        // The first call actually disposes the handle, and the following 99, will just silently exit.
        // 100 calls may be overkill, but:
        // If the same action is done 100 times, and it yields the expected result on all 100, its safe to assume that wont change.
        for (int i = 0; i < 100; i++) { 
            result.Dispose(); 
            Assert.True(result.Handle?.IsClosed);    
        }
    }

    /// <summary>
    /// Used by <see cref="ValidatePathHandle_Refuses_A_File_Inside_A_Symlinked_System_Directory_Unix"/> 
    /// </summary>
    internal static readonly string[] UnixSymlinkedDirectories = ["/tmp", "/var", "/etc", "/bin", "/lib"];



    /// <summary> Ensuring <see cref="ValidatePathHandle"/> rejects a regular file that sits in a symlinked directory at any depth.</summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Refuses_A_File_Inside_A_Symlinked_System_Directory_Unix()
    {
        var link = UnixSymlinkedDirectories.FirstOrDefault(IsSymlink);
        Skip.If(link is null, "This host has no known system symlink directory.");

        var file = Directory.EnumerateFiles(link!).FirstOrDefault();
        Skip.If(file is null, "The system symlink directory has no readable files.");

        using var result = ValidatePathHandle(file!, ValidationFlags.None);

        Assert.Null(result.Handle);
        Assert.Contains("symlink", result.Validation.FailureReason);
    }

    /// <summary>
    /// Ensures <see cref="SafeFileHandleMatchesFullPath"/> doesn't experience a regression in its defense against malicious, reserved, or invalid paths. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void SafeFileHandleMatchesFullPath_Rejects_Mismatching_Device_Id()
    {
        using var scratch = new ScratchSpace();

        var fullPath = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(fullPath);
        var identified  = Identify(rawPath: null, fullPath, out var identity);

        ArgumentException.ThrowIfNullOrEmpty(identity.FullPath, nameof(identity.FullPath));
        
        // This device id being incremented by 1 should cause a mismatch.
        identity = identity with { Dev = identity.Dev + 1 };
        
        SafeFileHandle? handle = default;
        
        try {
            handle = File.OpenHandle(identity.FullPath);
        }

        catch (Exception ex) {
            var exc = ex;
            throw exc;
        }

        Assert.False(
            SafeFileHandleMatchesFullPath(handle, identity.FullPath, identity)
        );
    }

    /// <summary>
    /// Ensures <see cref="SafeFileHandleMatchesFullPath"/> doesn't experience a regression in its defense against malicious, reserved, or invalid paths. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void SafeFileHandleMatchesFullPath_Rejects_Mismatching_Inode_Values()
    {
        using var scratch = new ScratchSpace();

        var fullPath = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(fullPath);
        var identified  = Identify(rawPath: null, fullPath, out var identity);

        ArgumentException.ThrowIfNullOrEmpty(identity.FullPath, nameof(identity.FullPath));
        
        // This Inode value being incremented by 1 should cause a mismatch.
        identity = identity with { Ino = identity.Ino + 1 };
        
        SafeFileHandle? handle = default;
        
        try {
            handle = File.OpenHandle(identity.FullPath);
        }

        catch (Exception ex) {
            var exc = ex;
            throw exc;
        }

        Assert.False(
            SafeFileHandleMatchesFullPath(handle, identity.FullPath, identity)
        );
    }

    /// <summary> 
    /// Ensures two <see cref="SafeFileHandle"/> on the same file return <c>true</c> when passed to <see cref="SafeFileHandleMatchesFullPath"/>. 
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void SafeFileHandleMatchesFullPath_Is_True_Using_Two_Handles_On_SamePath()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);
        using var firstHandle = File.OpenHandle(file);
        using var secondHandle = File.OpenHandle(file);

        // Ensuring the managed fstat/statx call on the first handle returned a 0 exit code.
        Assert.Equal(0, FStatManaged(firstHandle, out var st));

        // Ensuring the Inode value is set (non-zero)
        Assert.NotEqual((ulong)0, st.st_ino);

        var firstHandleIdentity = IdentityOf(st, file);
        var handleIsValid = SafeFileHandleMatchesFullPath(secondHandle, file, firstHandleIdentity);

        // Ensuring the PathIdentity of the first handle matches the second handle.
        Assert.True(handleIsValid);
    }

    /// <summary> 
    /// Ensures a <see cref="SafeHandle"/> for <c>path1</c> doesn't match the handle for <c>path2</c> when passed to <see cref="SafeFileHandleMatchesFullPath"/>. 
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void SafeFileHandleMatchesFullPath_Is_False_When_Path_Was_Swapped()
    {
        using var scratch = new ScratchSpace();
        var path1 = scratch.CreateFile("path1.txt");
        ArgumentException.ThrowIfNullOrEmpty(path1);
        
        var path2 = scratch.CreateFile("path2.txt");
        ArgumentException.ThrowIfNullOrEmpty(path2);
        
        using var pathOneHandle = File.OpenHandle(path1);
        using var pathTwoHandle = File.OpenHandle(path2);

        Assert.Equal(0, FStatManaged(pathOneHandle, out var st));

        var pathOneIdentity = IdentityOf(st, path1);

        var secondHandleMatchesFirstHandle = SafeFileHandleMatchesFullPath(pathTwoHandle, path2, pathOneIdentity);

        Assert.False(secondHandleMatchesFirstHandle);
    }


    /// <summary> 
    /// Ensures the following situation is not true: <br/> <br/>
    /// 
    /// <b>Backstory</b>:
    /// <list type="bullet">
    /// <item>
    /// A file at <c>path1</c> was identified as <c>ID1</c>, then moved to <c>path2</c>, leaving <c>path1</c> empty on disk, but its Inode remaining active.
    /// </item>
    /// 
    /// <item>
    /// A new file is created at <c>path1</c>, then this new file has is identified as <c>ID2</c>.
    /// </item> 
    /// </list>
    /// 
    /// <b>Result</b>: <br/><br/>
    /// <c>ID1</c> should NOT match <c>ID2</c>, as they are two different files, whose Inodes do not match.
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void SafeFileHandleMatchesFullPath_Is_False_When_Path_Was_Reused()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        using var original = File.OpenHandle(file);
        Assert.Equal(0, FStatManaged(original, out var st));

        File.Move(file, file + ".old");
        scratch.CreateFile("file.txt", "replacement");

        using var replacement = File.OpenHandle(file);
        Assert.False(SafeFileHandleMatchesFullPath(replacement, file, IdentityOf(st, file)));
    }


    /// <summary> 
    /// Ensures a closed <see cref="SafeHandle"/> is rejected by <see cref="FStatManaged"/> and <see cref="SafeFileHandleMatchesFullPath"/> returns <c>false</c> without any thrown exceptions. 
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void SafeFileHandleMatchesFullPath_Is_False_Without_Error_On_Closed_SafeHandle()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var handle = File.OpenHandle(file);

        // Ensuring an open handle passed to fstat(2)/statx(2) exits with a zero status code.
        Assert.Equal(0, FStatManaged(handle, out var st));
        handle.Dispose();

        // Ensuring a closed handle passed to fstat(2)/statx(2) exits with a non-zero status code.
        Assert.NotEqual(0, FStatManaged(handle, out _));

        var handleIdentity = IdentityOf(st, file);

        // Ensuring a closed handle is not classified as a match.
        var handleIdentityMatches = SafeFileHandleMatchesFullPath(handle, file, handleIdentity);

        Assert.False(handleIdentityMatches);
    }

    /// <summary> 
    /// Ensures a <see cref="SafeFileHandleMatchesFullPath"/> only returns <c>true</c> on Windows when the original handle path matches its final path. <br/>
    /// 
    /// This is tested using <see cref="TryGetSafeFileHandleFinalPathWindows"/>, and doesn't apply to Unix machines. </summary>
    [PlatformFact(TestPlatform.Windows)]
    [SupportedOSPlatform("windows")]
    public void SafeFileHandleMatchesFullPath_Properly_Classifies_Handle_On_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");
        ArgumentException.ThrowIfNullOrEmpty(file);

        var other = scratch.CreateFile("b.txt");
        ArgumentException.ThrowIfNullOrEmpty(other);
        using var handle = File.OpenHandle(file);

        Identify(file, file, out var identity);

        // Guards against the identity being built from the wrong handle fields.
        Assert.True(TryGetHandleInfoWindows(handle, out var info));
        Assert.Equal(info.Identifier, identity.Ino);

        Assert.True(SafeFileHandleMatchesFullPath(handle, file, identity));
        Assert.False(SafeFileHandleMatchesFullPath(handle, other, identity));

        // An identity without a file ID must fail closed.
        Assert.False(SafeFileHandleMatchesFullPath(handle, file, default));
    }

    /// <summary> Ensures <see cref="ValidatePathHandle"/> immediately rejects symlinks via the <c>beforeOpen</c> callback.</summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Rejects_Symlink_Swapped_At_Open()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("target.txt");
        var other = scratch.CreateFile("other.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);
        ArgumentException.ThrowIfNullOrEmpty(other);

        using var result = ValidatePathHandle(
            file,
            ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                // Moving the file instead of re-creating it, will ensure the original inode is not reallocated.
                File.Move(path, path + ".moved");
                File.CreateSymbolicLink(path, other);
                return true;
            }
        );

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("openat failed", result.Validation.FailureReason);
        Assert.DoesNotContain("path had changed", result.Validation.FailureReason);
    }

    /// <summary>
    /// Ensures <see cref="ValidatePathHandle"/> initially accepts a swapped regular file, and rejects it after open via the <c>beforeOpen</c> callback.
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Rejects_RegularFile_Swapped_After_Open()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("target.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        using var result = ValidatePathHandle(
            file,
            ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                // Moving the file instead of re-creating it, will ensure the original inode is not reallocated.
                File.Move(path, path + ".moved");
                File.WriteAllText(path, "replacement");
                return true;
            }
        );

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("path had changed", result.Validation.FailureReason);
    }

    /// <summary>
    /// Ensures <see cref="ValidatePathHandle"/> initally accepts a swapped named pipe, and is rejected after open via the <c>beforeOpen</c> callback.
    /// </summary>
    [SupportedOSPlatform("freebsd")]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Rejects_Fifo_Swapped_After_Open()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("target.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        using var result = ValidatePathHandle(
            file,
            ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                // Moving the file instead of re-creating it, will ensure the original inode is not reallocated.
                File.Move(path, path + ".moved");
                scratch.CreateNamedPipeUnix(Path.GetFileName(path));
                return true;
            }
        );

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("path had changed", result.Validation.FailureReason);
    }

    /// <summary> 
    /// Ensures <see cref="ValidatePathHandle"/> initally accepts a swapped directory, and is rejected after open via the <c>beforeOpen</c> callback.
    /// </summary> 
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Rejects_Directory_Swapped_After_Open()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("target.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        using var result = ValidatePathHandle(
            file,
            ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                // Moving the file instead of re-creating it, will ensure the original inode is not reallocated.
                File.Move(path, path + ".moved");
                Directory.CreateDirectory(path);
                return true;
            }
        );

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("path had changed", result.Validation.FailureReason);
    }

    /// <summary>
    /// Ensuring <see cref="ValidatePathHandle"/> initially accepts a swapped hard link to a target file, and then rejects it after open via the <c>beforeOpen</c> callback.
    /// </summary>
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    [SupportedOSPlatform("freebsd")]
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Rejects_HardLink_Swapped_PostOpen()
    {
        using var scratch = new ScratchSpace();
        var existingPath = scratch.CreateFile("target.txt");
        var targetPath = scratch.CreateFile("other.txt");

        ArgumentException.ThrowIfNullOrEmpty(existingPath);
        ArgumentException.ThrowIfNullOrEmpty(targetPath);

        using var result = ValidatePathHandle(
            existingPath,
            ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                // Moving the file instead of re-creating it, will ensure the original inode is not reallocated.
                File.Move(path, path + ".moved");
                var fileInfo = new FileInfo(path);
                CreateHardLinkUnix(targetPath, path);
                return true;
            }
        );

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("the path had changed between validation", result.Validation.FailureReason);
    }

    /// <summary>
    /// A native link(2) call for FreeBSD 12+, macOS 12+, and all ARM64/X64 Linux machines with glibc 2.28+ or musl 1.2.5+.</summary>
    /// <remarks>
    /// References: <br/>
    /// glibc: https://www.man7.org/linux/man-pages/man2/statx.2.html#HISTORY:~:text=Linux%204%2E11%2C%20glibc%202%2E28%2E <br/>
    /// musl: https://elixir.bootlin.com/musl/v1.2.5/source/include/unistd.h#L60
    /// macOS: https://man.freebsd.org/cgi/man.cgi?query=link&amp;apropos=0&amp;sektion=2&amp;manpath=macOS+12.7.3&amp;format=html
    /// FreeBSD: https://man.freebsd.org/cgi/man.cgi?query=link&amp;apropos=0&amp;sektion=2&amp;manpath=FreeBSD+15.2-RELEASE&amp;format=html
    /// docs: https://aquasecurity.github.io/tracee/v0.16/docs/events/builtin/syscalls/link/#arguments
    /// </summary>
    /// <param name="oldpath">Path to existing file. </param>
    /// <param name="newpath">Path to create the link at.</param>
    /// <returns>An exit code, zero for a successful call, and non-zero if an error occurred.</returns>
    [LibraryImport("libc", EntryPoint = "link", StringMarshalling = StringMarshalling.Utf8, SetLastError = true)]
    internal static partial int LinkNative(string oldpath, string newpath);


    /// <summary>
    /// The BCL in .NET 10 doesn't ship with support for creating hard links, this was introduced in .NET 11 Preview 4. <br/>
    /// This implementation mirrors the Unix interop put forth in https://github.com/dotnet/runtime/pull/120041
    /// </summary>
    /// <param name="existingPath">The existing path whose entry (inode or file id) will be linked to <paramref name="targetPath"/></param>
    /// <param name="targetPath">The path for the created hard link.</param>
    /// <exception cref="IOException"/>
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    [SupportedOSPlatform("freebsd")]
    internal static void CreateHardLinkUnix(string existingPath, string targetPath)
    {
        if (LinkNative(existingPath, targetPath) != 0) {
            throw new IOException($"link(2) failed with errno {Marshal.GetLastPInvokeError()}");
        }
    }
}
