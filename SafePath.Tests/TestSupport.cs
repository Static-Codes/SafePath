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
public enum TestPlatform
{
    /// <summary> Any Linux distro supported by .NET 10 (glibc 2.2.8+ or musl 1.2.5+). </summary>
    Linux,

    /// <summary> macOS 12+. </summary>
    MacOS,

    /// <summary> FreeBSD 12+. </summary>
    FreeBSD,
}

/// <summary> An extension of <see cref="FactAttribute"/> that includes compile-time platform checks. (Decorated via <c>[PlatformFact]</c>)  </summary> 
/// <remarks> 
/// <c>[PlatformFact(TestPlatform.X)]</c> will act as a <c>[SkippableFact]</c> if a decorated test doesn't support the current host at runtime. 
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PlatformFactAttribute : FactAttribute
{
    /// <summary> Skips the test if the host does not match <c>platform</c>. </summary>
    /// <param name="platform">The only platform this test is allowed to run on.</param>
    public PlatformFactAttribute(TestPlatform platform)
    {
        var matches = platform switch
        {
            TestPlatform.Linux => OperatingSystem.IsLinux(),
            TestPlatform.MacOS => OperatingSystem.IsMacOS(),
            TestPlatform.FreeBSD => OperatingSystem.IsFreeBSD(),
            _ => false,
        };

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
    /// <summary> The absolute path of the scratch directory. </summary>
    public string RootDirectory { get; } =
        Directory.CreateDirectory(
            Path.Combine(
                Path.GetTempPath(), 
                "safepath-scratch-" + Guid.NewGuid().ToString("N")
            )
        ).FullName;

    /// <summary> Creates <paramref name="fileName"/> inside <see cref="RootDirectory"/>. </summary>
    /// <param name="fileName">The filename to create.</param>
    /// <param name="content">The contents to be written to <paramref name="fileName"/></param>
    /// <returns>The absolute path of the newly created file, or <c>null</c> if an exception occurs.</returns>
    public string? CreateFile(string fileName, string content = "thisisadummyfilewithsomerandomcontentmybrainthoughtof.")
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
