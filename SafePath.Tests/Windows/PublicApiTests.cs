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

using SafePath.Tests.Shared;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Xunit;
using static SafePath.Library;
using static SafePath.Tests.Windows.Constants;
using static SafePath.Tests.Windows.Win32DriveUtilities;

namespace SafePath.Tests.Windows;

/// <summary> These tests cover the public API surface of SafePath for Windows 10/11 on x64. </summary>
public sealed partial class PublicApiTests
{
    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ScratchSpaceFiles_Are_ProperlyClassified() => LiveTests.ScratchSpace_Files_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Is_UserWritable"/>. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ScratchSpace_Is_UserWritable() => LiveTests.ScratchSpace_Is_UserWritable();

    /// <summary> See comments on <see cref="LiveTests.NonExistentPath_Is_StillValid"/>. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void MissingPath_Is_ValidInput() => LiveTests.NonExistentPath_Is_StillValid();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Returns_Usable_Handle"/>. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Returns_A_UsableHandle() => LiveTests.ValidatePathHandle_Returns_Usable_Handle();

    /// <summary> See comments on <see cref="LiveTests.Symlinks_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Symlinks_Are_ProperlyClassified() => LiveTests.Symlinks_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Refuses_A_Symlink"/>. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Refuses_A_Symlink() => LiveTests.ValidatePathHandle_Refuses_A_Symlink();

    /// <summary> Ensures case-insensitive system directories are reserved using both forward and back slashes as path separators. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void SystemDirectories_On_Boot_Drive_Are_Reserved()
    {
        Assert.True(IsReservedPath(SystemRoot + "Windows"));
        Assert.True(IsReservedPath(SystemRoot + @"Windows\System32\drivers"));
        Assert.True(IsReservedPath(SystemRoot + @"Program Files\Anything"));
        Assert.True(IsReservedPath(SystemRoot + @"Program Files (x86)\Anything"));
        Assert.True(IsReservedPath(SystemRoot + "ProgramData"));
        Assert.True(IsReservedPath(SystemRoot + @"WINDOWS\system32"));
        Assert.True(IsReservedPath(SystemRoot + "windows/System32"));
        Assert.True(IsReservedPath(SystemRoot + "System Volume Information"));
        Assert.True(IsReservedPath(SystemRoot + "$Recycle.Bin"));
        Assert.True(IsReservedPath(SystemRoot + "Recovery"));
    }

    /// <summary> Ensures case-insensitive system directories are reserved using both forward and back slashes as path separators. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void SystemDirectories_On_Non_Boot_Drive_Are_Not_Reserved()
    {
        var rootDirectory = GetUnusedDriveLetter() + @":\";
        Assert.False(IsReservedPath(rootDirectory  + "Windows"));
        Assert.False(IsReservedPath(rootDirectory + @"Windows\System32\drivers"));
        Assert.False(IsReservedPath(rootDirectory + @"Program Files\Anything"));
        Assert.False(IsReservedPath(rootDirectory + @"Program Files (x86)\Anything"));
        Assert.False(IsReservedPath(rootDirectory + "ProgramData"));
        Assert.False(IsReservedPath(rootDirectory + @"WINDOWS\system32"));
        Assert.False(IsReservedPath(rootDirectory + "windows/System32"));
        Assert.False(IsReservedPath(rootDirectory + "System Volume Information"));
        Assert.False(IsReservedPath(rootDirectory + "$Recycle.Bin"));
    }

    /// <summary> A file that another process holds exclusively is refused with a reason, not an exception. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Reports_A_Sharing_Violation_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("busy.txt")!;

        using var exclusive = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var result = ValidatePathHandle(file, ValidationFlags.IsFile);

        Assert.Null(result.Handle);
        Assert.Equal(FailureReasons.InUse, result.Validation.FailureReason);
    }

    /// <summary> Reservation matching is based off whole path segments, not string prefixes. <br/>
    /// This test guards against regression in the <see cref="ValidationFlags"/> <b>IsReserved</b>/<b>IsNotReserved</b></summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Reserved_Lookalikes_Are_Not_Reserved()
    {
        Assert.False(IsReservedPath(SystemRoot + "WindowsApps"));
        Assert.False(IsReservedPath(SystemRoot + "Windows.old"));
        Assert.False(IsReservedPath(SystemRoot + @"Users\someone\Documents"));
    }

    /// <summary> Ensures <see cref="ScratchSpace"/> the current platform's temporary directory is not reserved. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ScratchFile_Is_Not_Reserved_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var isReserved = IsReservedPath(file);
        Assert.False(isReserved);

        var validationResult = Validate(file, ValidationFlags.IsFile | ValidationFlags.IsNotReserved);
        Assert.True(validationResult.IsValid);
    }

    /// TODO: Create [PlatformSkippableTheory] using a similar approach to [PlatformFact].
    /// <summary> Ensures all variations of Windows Device namespace prefixes are reserved. </summary>
    [SkippableTheory]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"\\?\C:\temp\file.txt")]
    [InlineData("//./COM1")]
    [InlineData("//?/C:/temp/file.txt")]
    /// [InlineData("\\.\\pipe\\pipename")] // Ensuring Windows named pipes are reserved; only Unix named pipes are supported.
    public void DeviceNamespaces_Are_Reserved(string path)
    {
        Skip.IfNot(
            condition: OperatingSystem.IsWindows(), 
            reason: "Windows device namespaces only exist on Windows."
        );
        Assert.True(IsReservedPath(path));
    }

    /// <summary> Ensures that reserved Windows device names with trailing characters appended do not report as reserved. </summary>
    /// <param name="path">The path whose reservation status is to be checked.</param>
    [SkippableTheory]
    [InlineData("NUL:" )]
    [InlineData("COM1:")]
    [InlineData("COM2:")]
    [InlineData("COM3:")]
    [InlineData("COM4:")]
    [InlineData("COM5:")]
    [InlineData("COM6:")]
    [InlineData("COM7:")]
    [InlineData("COM8:")]
    [InlineData("COM9:")]
    [InlineData("LPT1:")]
    [InlineData("LPT2:")]
    [InlineData("LPT3:")]
    [InlineData("LPT4:")]
    [InlineData("LPT5:")]
    [InlineData("LPT6:")]
    [InlineData("LPT7:")]
    [InlineData("LPT8:")]
    [InlineData("LPT9:")]
    [InlineData("CONIN$")]
    [InlineData("CONOUT$")]
    public void DeviceNames_With_Trailing_Special_Characters_Are_Reserved(string path)
    {
        Skip.IfNot(
            condition: OperatingSystem.IsWindows(), 
            reason: "Windows device names are not reserved on Unix systems"
        );

        var pathIsReserved = IsReservedPath(path);
        
        Assert.True(pathIsReserved);
    }

    /// TODO: Create [PlatformSkippableTheory] using a similar approach to [PlatformFact].
    /// <summary> Ensures DOS device names are reserved. </summary>
    [SkippableTheory]

    [InlineData(@"C:\work\NUL" )]
    [InlineData(@"C:\work\COM1")]
    [InlineData(@"C:\work\COM2")]
    [InlineData(@"C:\work\COM3")]
    [InlineData(@"C:\work\COM4")]
    [InlineData(@"C:\work\COM5")]
    [InlineData(@"C:\work\COM6")]
    [InlineData(@"C:\work\COM7")]
    [InlineData(@"C:\work\COM8")]
    [InlineData(@"C:\work\COM9")]
    [InlineData(@"C:\work\LPT1")]
    [InlineData(@"C:\work\LPT2")]
    [InlineData(@"C:\work\LPT3")]
    [InlineData(@"C:\work\LPT4")]
    [InlineData(@"C:\work\LPT5")]
    [InlineData(@"C:\work\LPT6")]
    [InlineData(@"C:\work\LPT7")]
    [InlineData(@"C:\work\LPT8")]
    [InlineData(@"C:\work\LPT9")]
    [InlineData(@"C:\work\CON")]
    [InlineData(@"C:\work\con")]
    [InlineData(@"C:\work\NUL.txt")]
    [InlineData(@"C:\work\aux.tar.gz")]
    [InlineData(@"C:\work\PRN")]
    [InlineData(@"C:\work\LPT9.log")]
    [InlineData(@"C:\work\CON \file.txt")]
    [InlineData(@"C:\CON\work\file.txt")]
    public void Dos_DeviceNames_Are_Reserved(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows(), "DOS device names only apply to Windows machines.");

        Assert.True(IsReservedPath(path));
    }

    /// <summary> Ensures filenames that end with a device name are accepted as input. </summary>
    [SkippableTheory]
    [InlineData(@"C:\work\CONSOLE")]
    [InlineData(@"C:\work\COM10")]
    [InlineData(@"C:\work\NULL.txt")]
    [InlineData(@"C:\work\PRNT")]
    [InlineData(@"C:\work\AUXILIARY.dat")]
    public void PathEndingWith_ReservedDeviceName_Is_Not_Reserved_Windows(string path)
    {
        Skip.IfNot(OperatingSystem.IsWindows(), "DOS device names only apply to Windows machines.");
        Assert.False(IsReservedPath(path));
    }



    # region Testing Unix-only functionality on Windows, to validate error handling
    
    /// <summary> Ensures that requests for a Unix-only flag provide a failure reason on Windows hosts. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void UnixOnly_PositiveFlags_Provide_Failure_Reason_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        foreach (var flag in new[] { ValidationFlags.IsPipe, ValidationFlags.IsSocket, ValidationFlags.IsBlockDevice })
        {
            var result = Validate(file, flag);

            Assert.False(result.IsValid, $"{flag} should not be satisfiable on Windows.");
            Assert.Contains("not available", result.FailureReason, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary> Ensures that requests for negative Unix-only flags are accepted on Windows. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void UnixOnly_NegativeFlags_AreAccepted_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        var flags = ValidationFlags.IsNotPipe | ValidationFlags.IsNotSocket | ValidationFlags.IsNotBlockDevice;
        Assert.True(Validate(file, flags).IsValid);
    }

    /// <summary> Ensures that <see cref="IsPipe"/>, <see cref="IsSocket"/>, and <see cref="IsBlockDevice"/> (which only apply to Unix), return false on Windows, instead of throwing any exceptions. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void UnixOnly_Helpers_ReturnFalse_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        Assert.Equal(UnixFileType.None, GetUnixFileType(file));
        Assert.False(IsPipe(file));
        Assert.False(IsSocket(file));
        Assert.False(IsBlockDevice(file));
        Assert.False(IsBlockDevice("/dev/sda"));
    }

    #endregion

    /// <summary> Ensures directories and files (both normal and read-only) are properly classified. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Files_And_Directories_Are_ProperlyClassified_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("readonly.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        try
        {
            var fileResult = Validate(file, ValidationFlags.None);
            var directoryResult = Validate(scratch.RootDirectory, ValidationFlags.None);

            Assert.True(fileResult.Identified.HasFlag(ValidationFlags.IsFile));
            Assert.False(fileResult.Identified.HasFlag(ValidationFlags.IsDirectory));
            Assert.True(directoryResult.Identified.HasFlag(ValidationFlags.IsDirectory));
            Assert.False(directoryResult.Identified.HasFlag(ValidationFlags.IsFile));
        }
        finally { File.SetAttributes(file, FileAttributes.Normal); }
    }

    /// <summary> Ensures that a symlink to a directory is classified as both a symlink and a directory. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void SymlinkedDirectory_Is_Classified_As_Symlink_And_Directory_Windows()
    {
        using var scratch = new ScratchSpace();
        var target = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "target")).FullName;
        var link = Path.Combine(scratch.RootDirectory, "link");

        LiveTests.CreateSymlink_Or_SkipCall(link, target, isDirectory: true);

        Assert.True(IsSymlink(link));
        Assert.False(IsSymlink(target));
        Assert.True(Validate(link, ValidationFlags.IsSymlink | ValidationFlags.IsDirectory).IsValid);
    }

    /// <summary> A Windows NTFS Junction Link redirects an entire directory to another path, therefore it should resolve as a symlink. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void JunctionLink_Is_ProperlyClassified_As_Symlink_Windows()
    {
        using var scratch = new ScratchSpace();
        var flags = ValidationFlags.IsSymlink | ValidationFlags.IsDirectory;

        var targetPath = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "target")).FullName;
        
        var nestedFile = Path.Combine(targetPath, "inside.txt");
        
        scratch.CreateFile(nestedFile);
        
        var junctionPath = Path.Combine(scratch.RootDirectory, "junction");

        var redirectedNestedFile = Path.Combine(junctionPath, "inside.txt");

        var psi = new ProcessStartInfo() { 
            FileName = "cmd.exe",
            Arguments = $"/c mklink /J \"{junctionPath}\" \"{targetPath}\"",
            UseShellExecute = false, 
            CreateNoWindow = true, 
            RedirectStandardOutput = true, 
            RedirectStandardError = true 
        };

        using var process = Process.Start(psi) ?? throw new Exception("Failed to start a mklink process.");
        
        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();

        Skip.If(
            condition: process.ExitCode != 0, 
            reason: $"mklink /J failed with exit code {process.ExitCode}."
        );

        Assert.True(IsSymlink(junctionPath));
        Assert.True(Validate(junctionPath, flags).IsValid);
        Assert.True(IsSymlink(redirectedNestedFile));
    }

    /// <summary> Ensures 8.3 short files open, because their final path is computed before any comparison. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Opens_ShortName_Paths_Windows()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("a-random-file-with-a-name-of-the-8_3-short-name.txt");

        ArgumentException.ThrowIfNullOrEmpty(file);

        Assert.True(file.Length <= PathLength.Max);

        // A TCHAR is simply a UTF16 code unit (\UXXXX), so 1 TCHAR fits 2 bytes.
        // PathLength.Max on Windows resolves to "260".
        // This limit is correct when in a managed environment; .NET maps "char" and "string.Length" to UTF16 code unit.
        // When doing native interop, manual conversion is required to ensure data is properly marshalled from unmanaged to managed contexts.
        var shortPathBuffer = new char[PathLength.Max];
        
        // GetShortPathNameW returns the length (in TChars) of the UTF16 encoded string that is copied to shortPathBuffer.
        var shortPathBufferSizeInTchars = GetShortPathNameW(file, shortPathBuffer, (uint)shortPathBuffer.Length);

        // Encoding.*.GetString reads from a byte array, so the above value must be converted from TChars to bytes.
        var shortPathBufferSizeInBytes = (int)shortPathBufferSizeInTchars * sizeof(char);
        
        var shortPath = new string(shortPathBuffer, 0, (int)shortPathBufferSizeInTchars);

        Assert.True(shortPath is string s && 
                    s is not null &&
                    s.Length <= PathLength.Max);

        Assert.True(Validate(shortPath, ValidationFlags.IsFile).IsValid);

        Skip.If(
            condition: shortPathBufferSizeInTchars == 0 || string.Equals(shortPath, file, StringComparison.OrdinalIgnoreCase), 
            reason: "8.3 short file names are disabled on this host."
        );

        // Ensuring the short path can be opened.
        using var result = ValidatePathHandle(shortPath, ValidationFlags.IsFile);

        Assert.True(result.Validation.IsValid, result.Validation.FailureReason);
        Assert.NotNull(result.Handle);
    }

    /// <summary> Ensures that directories on Windows are never opened as handles. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Directory_Returns_No_Handle_Windows()
    {
        using var scratch = new ScratchSpace();

        using var result = ValidatePathHandle(scratch.RootDirectory, ValidationFlags.IsDirectory);

        Assert.Null(result.Handle);
        Assert.Contains("regular", result.Validation.FailureReason);
    }

    /// <summary> A native call to <c>GetShortPathNameW</c> on Windows 10/11 hosts.</summary>
    /// <remarks>Reference: https://learn.microsoft.com/en-us/windows/win32/api/FileAPI/nf-fileapi-getshortpathnamew </remarks>
    /// <param name="longPath"></param>
    /// <param name="shortPath">A pointer to a buffer to receive the null-terminated short form of the path that <paramref name="longPath"/> specifies.</param>
    /// <param name="bufferLength">The size of the buffer that lpszShortPath points to, in TCHARs, (1 TCHAR fits 2 bytes).</param>
    /// <returns>If the function succeeds, the return value is the length, in TCHARs, of the string that is copied to lpszShortPath, not including the terminating null character.
    /// 
    /// If the lpszShortPath buffer is too small to contain the path, the return value is the size of the buffer, in TCHARs, that is required to hold the path and the terminating null character.
    /// 
    /// If the function fails for any other reason, the return value is zero.
    /// </returns>
    [LibraryImport("kernel32.dll", EntryPoint = "GetShortPathNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetShortPathNameW(string longPath, [Out]char[] shortPath, uint bufferLength);

    
    /// <summary> Ensures <see cref="ValidatedHandleResult"/> rejects both mapped network shares and virtual drives. </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Rejects_Mapped_Network_And_Virtual_Drives_Windows()
    {
        using var scratch = new ScratchSpace();
        string targetDir = Path.Combine(scratch.RootDirectory, "targetDir");
        scratch.CreateDirectory(targetDir);

        string targetFile = Path.Combine(targetDir, "targetFile.txt");
        scratch.CreateFile(targetFile, content: "test");

        string? virtualDriveRoot = null;
        string? mappedDriveRoot = null;

        try
        {
            virtualDriveRoot = CreateVirtualDrive(targetDir);
            string virtualFilePath = Path.Combine(virtualDriveRoot, "targetFile.txt");

            using var virtualDriveResult = ValidatePathHandle(
                path: virtualFilePath,
                requested: ValidationFlags.IsFile,
                access: FileAccess.Read,
                rejectSubAndSuperscriptChars: false
            );

            Assert.False(virtualDriveResult.Validation.IsValid);
            Assert.Null(virtualDriveResult.Handle);
            Assert.Equal(FailureReasons.ChangedAtOpen, virtualDriveResult.Validation.FailureReason);

            mappedDriveRoot = CreateMappedNetworkDrive(targetDir);
            if (mappedDriveRoot is not null)
            {
                string mappedFilePath = Path.Combine(mappedDriveRoot, "targetFile.txt");

                using var mappedResult = ValidatePathHandle(
                    path: mappedFilePath,
                    requested: ValidationFlags.IsFile,
                    access: FileAccess.Read,
                    rejectSubAndSuperscriptChars: false
                );

                Assert.False(mappedResult.Validation.IsValid);
                Assert.Null(mappedResult.Handle);
                Assert.Contains(
                    [FailureReasons.ChangedAtOpen, FailureReasons.NoFileId], 
                    reason => reason == mappedResult.Validation.FailureReason
                );
            }
        }
        finally
        {
            RemoveNetworkOrVirtualDrive(virtualDriveRoot, isVirtual: true);
            RemoveNetworkOrVirtualDrive(mappedDriveRoot, isVirtual: false);
        }
    }

    
}