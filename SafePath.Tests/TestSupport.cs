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
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Xunit;

namespace SafePath.Tests;

/// <summary> Represents supported hosts that a <see cref="PlatformFactAttribute"/> may target. </summary>
[Flags]
public enum TestPlatform
{
    /// <summary> Any Linux distro supported by .NET 10 (glibc 2.2.8+ or musl 1.2.5+). [ARM64/X64]</summary>
    Linux = 1 << 0,

    /// <summary> macOS 12+. [ARM64/X64] </summary>
    MacOS = 1 << 1,

    /// <summary> FreeBSD 12+. [ARM64/X64] </summary>
    FreeBSD = 1 << 2,
    
    /// <summary> Windows 10/11. [X64 Only] </summary>
    Windows = 1 << 3,
}

/// <summary> An extension of <see cref="FactAttribute"/> that includes compile-time platform checks. (Decorated via <c>[PlatformFact]</c>)  </summary> 
/// <remarks> 
/// <c>[PlatformFact(TestPlatform.X)]</c> will act as a <c>[SkippableFact]</c> if a decorated test doesn't support the current host at runtime.<br/>
/// <c>[PlatformFact(TestPlatform.X | TestPlatform.Y)]</c> is also supported. 
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PlatformFactAttribute : SkippableFactAttribute
{
    /// <summary> Skips the test if the host does not match <c>platform</c>. </summary>
    /// <param name="platform">The only platform(s) this test is allowed to run on.</param>
    public PlatformFactAttribute(TestPlatform platform)
    {
        var matches =
            (platform.HasFlag(TestPlatform.Linux) && OperatingSystem.IsLinux()) ||
            (platform.HasFlag(TestPlatform.MacOS) && OperatingSystem.IsMacOS()) ||
            (platform.HasFlag(TestPlatform.FreeBSD) && OperatingSystem.IsFreeBSD());

        if (!matches) { 
            Skip = $"This test requires {platform}, but the current host is {RuntimeInformation.OSDescription}"; 
        }
    }
}

/// <summary> 
/// A simple wrapper around <c>IDisposable</c>. <br/>
/// When instantiated, <see cref="ScratchSpace"/> creates a temporary directory for the test session. <br/>
/// Once execution finished, this object is disposed, and the directory's content is recursively deleted. 
/// </summary>
internal sealed class ScratchSpace : IDisposable
{
    /// <summary> The absolute path of the scratch directory, that is guaranteed to be user-writable, regardless of host platform. </summary>
    /// <remarks> 
    /// As of SafePath v0.1.1.0-prelease, the following tests ensure that no behavioral regressions are pushed to origin:
    /// <list type="bullet">
    /// <item><see cref="LiveChecks.ScratchSpaceIsUserWritable"/></item>
    /// <item><see cref="LiveChecks.ScratchSpaceFilesAreProperlyClassified"/></item>
    /// </list>
    /// </remarks> 
    public string RootDirectory { get; } =
        Directory.CreateDirectory(
            Path.Combine(
                GetRootScratchDirectoryPath(), 
                "safepath-scratch-" + Guid.NewGuid().ToString("N")
            )
        ).FullName;
 
    /// <summary> Resolves the parent directory where scratch spaces will be created during test execution. </summary>
    /// <remarks>
    /// <b>Unix-like:</b>
    /// <list type="bullet">
    /// <item><c>Path.GetTempPath()</c> is passed to <see cref="FindUserWritableRoot"/> which in turn calls itself recursively until the path is guaranteed not to be a symbolic link. </item><br/>
    /// <b>Linux/Windows:</b>
    /// <item><c>Path.GetTempPath()</c> is called directly.</item>
    /// </list>
    /// </remarks>
    /// <returns>A parent directory. </returns>
    private static string GetRootScratchDirectoryPath()
    {
        var tempPath = Path.GetTempPath();

        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsFreeBSD()) { return tempPath; }
 
        return FindUserWritableRoot(tempPath, currentDepth: 0);
    }
 
    /// <summary> 
    /// Iterates through each child segment of <paramref name="path"/>, starting at its root. <br/>
    /// If a child segment is a symbolic link, a recursive call is made, with <paramref name="currentDepth" incremented by 1. 
    /// </summary>
    /// <param name="path">The path whose parent segments will be probed.</param>
    /// <param name="currentDepth">The current recursion depth; If this reaches 20, an <see cref="IOException"/> is thrown.</param>
    /// <returns>An absolute path that contains no symlinked parents.</returns>
    /// <exception cref="IOException"/>
    private static string FindUserWritableRoot(string path, int currentDepth)
    {
        if (currentDepth > 20) { 
            throw new IOException($"SafePath.Tests.ScratchSpace.ResolveSymlinkedParents, only supports a depth of 20, for symbolic link resolution."); 
        }
 
        var fullPath = Path.GetFullPath(path);
        var rootDirectory = Path.GetPathRoot(fullPath)!;

        // This loop will continue until rootDirectory is guaranteed to not be a symlinked directory.
        foreach (var childSegment in fullPath[rootDirectory.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var childPath = Path.Combine(rootDirectory, childSegment);
 
            // Directory.ResolveLinkTarget will return null, if a symbolic link is not present in childPath.
            // .NET automatically converts relative targets to their absolute paths.
            var target = Directory.ResolveLinkTarget(childPath, returnFinalTarget: true);

            // If the resolved target is inside a symlinked directory, the target is resolved again using its full path.
            // This ensures the returned rootDirectory will NOT be a symbolic link.
            rootDirectory = target is null ? childPath : 
                            FindUserWritableRoot(target.FullName, currentDepth + 1);
        }
 
        return rootDirectory;
    }
 

    /// <summary> Creates <paramref name="fileName"/> inside <see cref="RootDirectory"/>. </summary>
    /// <param name="fileName">The filename to create.</param>
    /// <param name="content">The contents to be written to <paramref name="fileName"/></param>
    /// <returns>The absolute path of the newly created file, or <c>null</c> if an exception occurs.</returns>
    public string? CreateFile(string fileName, string content = "this-is-a-dummy-file-my-brain-thought-of.")
    {

        var fullPath = Path.Combine(RootDirectory, fileName);
        
        try 
        {
            if (Path.Exists(fullPath)) {
                Console.WriteLine($"A file already exists at '{fullPath}'");
                Console.WriteLine("Deleting..");
                File.Delete(fullPath);
                Console.WriteLine($"Deleted old file at '{fullPath}'");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to delete the existing file at '{fullPath}'");
            Console.WriteLine($"[ERROR]: {ex}");
            return null;
        }

        try {
            File.WriteAllText(fullPath, content);
            return fullPath;
        }

        catch (Exception ex)
        {
            Console.WriteLine($"Failed to create file at '{fullPath}'");
            Console.WriteLine($"[ERROR]: {ex}");
            return null;
        }
    }

    /// <summary> Creates a named pipe inside <see cref="RootDirectory"/> at <paramref name="pipeName"/>. </summary>
    /// <param name="name">The named pipe's file name.</param>
    /// <returns>The absolute path of the newly created pipe on success, otherwise an <c>InvalidOperationException</c> is thrown.</returns>
    /// <exception cref="InvalidOperationException"/>
    [SupportedOSPlatform("freebsd")]
    [SupportedOSPlatform("osx")]
    public string CreateNamedPipeUnix(string pipeName)
    {
        var path = Path.Combine(RootDirectory, pipeName);

        var psi = new ProcessStartInfo() { 
            FileName = "mkfifo", 
            Arguments = path,
            UseShellExecute = false 
        };
        
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Unable to start the mkfifo process.");

        process.WaitForExit();

        if (process.ExitCode != 0) { 
            throw new InvalidOperationException($"mkfifo exited with {process.ExitCode}"); 
        }

        return path;
    }

    /// <summary> Removes all content from <see cref="RootDirectory"/> and then disposes the <see cref="ScratchSpace"/>. </summary>
    public void Dispose()
    {
        try { Directory.Delete(RootDirectory, recursive: true); }
        catch (Exception) { }
    }
}
