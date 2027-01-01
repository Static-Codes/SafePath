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
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace SafePath.Tests.Shared;

/// TODO: Fold out each platform into their supported architectures; i.e, Windows_X64, MacOS_ARM64, etc.
/// <summary> Represents supported hosts that a <see cref="PlatformFactAttribute"/> may target. </summary>
[Flags]
public enum TestPlatform
{
    /// <summary> No test platform specified, this will result in an exception. </summary>
    None = 0,

    /// <summary> Windows 10/11. [X64 Only] </summary>
    Windows = 1 << 0,
    
    /// <summary> macOS 12+. [ARM64/X64] </summary>
    MacOS = 1 << 1,

    /// <summary> Any Linux distro supported by .NET 10 (glibc 2.28+ or musl 1.2.5+). [ARM64/X64]</summary>
    Linux = 1 << 2,
    
    /// <summary> FreeBSD 12+. [ARM64/X64] </summary>
    FreeBSD = 1 << 3,
    
    /// <summary> 
    /// A Linux distro running under the Windows Subsystem for Linux. Tests marked <see cref="Linux"/> also run there. 
    /// </summary>
    WSL = 1 << 4,
    
    /// <summary> 
    /// All supported test platforms (Excluding <see cref="WSL"/>.
    /// </summary>
    All = Windows | MacOS | Linux | FreeBSD
}


/// <summary> An extension of <see cref="FactAttribute"/> that includes compile-time platform checks, and <c>Skip.If/SkipIfNot</c>. </summary> 
/// <remarks> 
/// <c>[PlatformFact(TestPlatform.X)]</c> will act as a <c>[SkippableFact]</c> if a decorated test doesn't support the current host at runtime.<br/>
/// <c>[PlatformFact(TestPlatform.X | TestPlatform.Y)]</c> is also supported. 
/// </remarks>
[XunitTestCaseDiscoverer("SafePath.Tests.Shared.PlatformFactDiscoverer", "SafePath.Tests")]
[AttributeUsage(AttributeTargets.Method)]
public sealed class PlatformFactAttribute(TestPlatform platform) : FactAttribute
{
    public TestPlatform Platform { get; } = platform;
}

/// <summary>
/// A sealed implementation of <see cref="IXunitTestCaseDiscoverer"/> utilized by <see cref="PlatformFactAttribute"/> to determine (at runtime), if the current test is supported by the current host. <br/>
/// 
/// Xunit locates this class through the <see cref="XunitTestCaseDiscovererAttribute"/> decorating <see cref="PlatformFactAttribute"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>If any of the requested <see cref="TestPlatform"/> flags matches the current host, a <see cref="SkippableFactTestCase"/> is returned, and the test is ran with <c>Skip.If/Skip.IfNot</c> remaining accessible from inside the test's body declaration.
/// </item>
/// <item>
/// If none of the requested flags matches the current host, a <see cref="PlatformSkippedTestCase"/> is returned, and the test is reported as skipped.
/// </item>
/// </list>
/// </remarks>
/// <param name="messageSink">Xunit provides a message sink for diagnostic purposes, this is passed to every test, regardless of host.</param>
public sealed class PlatformFactDiscoverer(IMessageSink messageSink) : IXunitTestCaseDiscoverer
{
    // Avoiding a TOCTOU race condition that was present when referencing messageSink directly.
    private readonly IMessageSink _messageSink = messageSink;

    /// <summary>
    /// Invokes <see cref="IsCurrentHostInPlatform"/> to determine if the current host matches the provided <see cref="TestPlatform"/>(s).
    /// </summary>
    /// <remarks>
    /// This is called by Xunit on every test that is decorated with <see cref="PlatformFactAttribute"/>.<br/>
    /// <see cref="PlatformFactAttribute"/> supports the following formats:
    /// <list type="bullet"/>
    /// <item><c>[PlatformFactAttribute(TestPlatform.X)]</c> for a single platform.</item>
    /// <item><c>[PlatformFactAttribute(TestPlatform.X | TestPlatform.Y)]</c> for multiples platforms (notice the bitwise or operator). </item>
    /// </remarks>
    /// <param name="discoveryOptions">Supplied by Xunit during a session, responsible for resolving the test cases' method display settings.</param>
    /// <param name="testMethod">
    /// The test that xUnit will run on the <see cref="TestPlatform"/> defined in <see cref="PlatformFactAttribute"/>.</param>
    /// <param name="factAttribute">The <see cref="PlatformFactAttribute"/> decorating <paramref name="testMethod"/>.</param>
    /// <returns> 
    /// If <see cref="IsCurrentHostInPlatform"/> returns true, a <see cref="SkippableFactTestCase"/> is returned, otherwise a <see cref="PlatformSkippedTestCase"/>
    /// </returns>
    public IEnumerable<IXunitTestCase> Discover(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo factAttribute)
    {   
        // Roslyn will produce a binary (portable IL assembly) with TestPlatform flags being evaluated and folded into a single value at compile time.
        // This value is stored in the metadata of the [PlatformFact] decorator, and evaluated using IsCurrentHostInPlatform at runtime.
        var platform = (TestPlatform)factAttribute.GetConstructorArguments().Single();
                                                  
        var defaultMethodDisplay = discoveryOptions.MethodDisplayOrDefault();
        var defaultMethodDisplayOptions = discoveryOptions.MethodDisplayOptionsOrDefault();

        if (!IsCurrentHostInPlatform(platform))
        {
            // Since Xunit requires Discover to return an IEnumerable (which is an iterable), yield is required to avoid CS1622:
            //
            // Cannot return a value from an iterator. 
            // Use the yield return statement to return a value, or yield break to end the iteration.
            yield return new PlatformSkippedTestCase(
                _messageSink,
                defaultMethodDisplay,
                defaultMethodDisplayOptions,
                testMethod,
                $"This test requires {platform}, but the current host is {RuntimeInformation.OSDescription}."
            );

            // Ending execution to avoid a SkippableFactTestCase being added to the returned IEnumerable.
            yield break;
        }

        // If the host does match atleast one of the TestPlatform(s) provided, the test runs as intended.
        yield return new SkippableFactTestCase(
            [typeof(Xunit.SkipException).FullName!],
            _messageSink,
            defaultMethodDisplay,
            defaultMethodDisplayOptions,
            testMethod
        );
    }

    /// <summary> 
    /// Determines whether any <see cref="TestPlatform"/>(s) in <paramref name="platform"/> match the current host running the unit tests. 
    /// </summary>
    /// <remarks>
    /// Each <see cref="TestPlatform"/> flag is checked via a call to their associated BCL <see cref="OperatingSystem"/> function.
    /// <list type="bullet">
    /// <item><see cref="TestPlatform.Linux"/> → <see cref="OperatingSystem.IsLinux"/></item>
    /// <item><see cref="TestPlatform.MacOS"/> → <see cref="OperatingSystem.IsMacOS"/></item>
    /// <item><see cref="TestPlatform.FreeBSD"/> → <see cref="OperatingSystem.IsFreeBSD"/></item>
    /// <item><see cref="TestPlatform.Windows"/> → <see cref="OperatingSystem.IsWindows"/></item>
    /// </list>
    /// </remarks>
    /// <param name="platform">
    /// The value that was evaluated at compile-time from the <see cref="TestPlatform"/>(s) passed to <see cref="PlatformFactAttribute"/>.
    /// </param>
    /// <returns><c>true</c> if one flag matches the current host, otherwise <c>false</c>.</returns>
    private static bool IsCurrentHostInPlatform(TestPlatform platform)
    {
        // TODO: Uncomment this once the TODO on L30 is addressed on all test cases.
        // return  (platform & TestPlatform.Linux_X64) != 0     && OperatingSystem.IsLinux() 
        //                                                      && RuntimeInformation.OSArchitecture is Architecture.X64) ||
        
        //         (platform & TestPlatform.Linux_ARM64) != 0   && OperatingSystem.IsLinux() 
        //                                                      && RuntimeInformation.OSArchitecture is Architecture.Arm64) ||

        //         (platform & TestPlatform.MacOS_ARM64) != 0   && OperatingSystem.IsMacOSVersionAtLeast(12) 
        //                                                      && RuntimeInformation.OSArchitecture is Architecture.Arm64) ||

        //         (platform & TestPlatform.MacOS_X64) != 0     && OperatingSystem.IsMacOSVersionAtLeast(12) 
        //                                                      && RuntimeInformation.OSArchitecture is Architecture.X64) ||

        //        (platform & TestPlatform.FreeBSD_X64) != 0    && OperatingSystem.IsFreeBSDVersionAtLeast(12) 
        //                                                      && RuntimeInformation.OSArchitecture is Architecture.X64) ||
                
        //        (platform & TestPlatform.FreeBSD_ARM64) != 0 && OperatingSystem.IsFreeBSDVersionAtLeast(12) 
        //                                                     && RuntimeInformation.OSArchitecture is Architecture.Arm64) ||

        //        (platform & TestPlatform.Windows_X64) != 0   && OperatingSystem.IsWindowsVersionAtLeast(10) 
        //                                                     && RuntimeInformation.OSArchitecture is Architecture.X64);
        
        if (platform == TestPlatform.None) {
            throw new ArgumentException("At least one TestPlatform flag must be specified.", nameof(platform));
        }
        
        return (platform.HasFlag(TestPlatform.Linux) && OperatingSystem.IsLinux())
            || (platform.HasFlag(TestPlatform.WSL) && Library.IsWsl)
            || (platform.HasFlag(TestPlatform.MacOS) && OperatingSystem.IsMacOS())
            || (platform.HasFlag(TestPlatform.FreeBSD) && OperatingSystem.IsFreeBSD())
            || (platform.HasFlag(TestPlatform.Windows) && OperatingSystem.IsWindows());
    }
}

/// <summary>
/// Represents an Xunit test case that will always report as skipped. <br/>
/// Used by <see cref="PlatformFactDiscoverer"/> to indicate the <see cref="TestPlatform"/>(s) provided to a <see cref="PlatformFactAttribute"/> don't match the current host, so the test shouldn't run.
/// </summary>
internal sealed class PlatformSkippedTestCase : XunitTestCase
{
    [Obsolete(
        message: "An XunitTestCase implementation does not allow an empty constructor in XUnit v2.X, for any reason.", 
        error: true
    )]
    public PlatformSkippedTestCase() { }

    // Avoiding a TOCTOU race condition that was present when referencing skipReason directly.
    private string _skipReason = string.Empty;
    
    /// <summary> 
    /// Creates an <see cref="XunitTestCase"/> for <paramref name="testMethod"/> that will report as skipped, citing <paramref name="skipReason"/>. 
    /// </summary>
    /// <param name="messageSink">Xunit provides a message sink for diagnostic purposes, this is passed to every test, regardless of host.</param>
    /// <param name="defaultMethodDisplay">An enum member from <see cref="TestMethodDisplay"/> that will dictate the format of displayed tests.</param>
    /// <param name="defaultMethodDisplayOptions">
    /// A member <see cref="TestMethodDisplayOptions"/> defining any extra formatting options required (ontop of <paramref name="defaultMethodDisplay"/> 
    /// </param>
    /// <param name="testMethod">The test method being skipped.</param>
    /// <param name="skipReason">The message runners display beside the skipped test, naming the required platform(s) and the current host.</param>
    public PlatformSkippedTestCase(
        IMessageSink messageSink,
        TestMethodDisplay defaultMethodDisplay,
        TestMethodDisplayOptions defaultMethodDisplayOptions,
        ITestMethod testMethod,
        string skipReason
    ) : base(messageSink, defaultMethodDisplay, defaultMethodDisplayOptions, testMethod)
    {
        _skipReason = skipReason;
        SkipReason = skipReason;
    }

    protected override string GetSkipReason(IAttributeInfo factAttribute) => _skipReason;

    public override void Serialize(IXunitSerializationInfo data)
    {
        base.Serialize(data);
        data.AddValue("PlatformSkipReason", _skipReason);
    }

    // public override void Deserialize(IXunitSerializationInfo data)
    // {
    //     _skipReason = data.GetValue<string>("PlatformSkipReason") ?? string.Empty;
    //     SkipReason = _skipReason;
    //     base.Deserialize(data);
    // }
    public override void Deserialize(IXunitSerializationInfo data)
    {
        _skipReason = data.GetValue<string>("PlatformSkipReason");
        base.Deserialize(data);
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
    /// As of SafePath v1.0.0.0-rc1, the following tests ensure that no behavioral regressions are pushed to origin:
    /// <list type="bullet">
    /// <item><see cref="LiveTests.ScratchSpace_Is_UserWritable"/></item>
    /// <item><see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/></item>
    /// </list>
    /// </remarks> 
    public string RootDirectory { get; } =
        Directory.CreateDirectory(
            Path.Combine(
                GetRootScratchDirectoryPath(), 
                "safepath-scratch-" + Guid.NewGuid().ToString("N")[..16]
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

        // Every Unix-like host resolves symlinked ancestors (macOS: /var -> /private/var, but a symlinked TMPDIR is possible anywhere).
        if (OperatingSystem.IsWindows()) { return tempPath; }
 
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
    public string? CreateFile(string fileName, string? content = "this-is-a-dummy-file-my-brain-thought-of.")
    {

        var fullPath = Path.Combine(RootDirectory, fileName);

        if (Library.PathIsEmptyOrTooLong(fullPath, out var exception)) { throw exception!; } 
        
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

    /// <summary> Creates <paramref name="directoryName"/> inside <see cref="RootDirectory"/>. </summary>
    /// <param name="directoryName">The name of the directory that will be created.</param>
    /// <param name="mode">The <see cref="UnixFileMode"> to assign to <paramref name="directoryName"/></param>
    /// <returns>The absolute path of the newly created directory, or <c>null</c> if the directory already exists or an exception occurs.</returns>
    public string? CreateDirectory(string directoryName, UnixFileMode mode = UnixFileMode.None)
    {

        var fullPath = Path.Combine(RootDirectory, directoryName);
        
        if (Path.Exists(fullPath)) {
            Console.WriteLine($"A directory already exists at '{fullPath}'");
            return null;
        }

        try {
            if (OperatingSystem.IsWindows()) {
                Directory.CreateDirectory(fullPath);
            } else {
                Directory.CreateDirectory(fullPath, mode);
            }
            return fullPath;
        }

        catch (Exception ex)
        {
            Console.WriteLine($"Failed to create directory at '{fullPath}'");
            Console.WriteLine($"[ERROR]: {ex}");
            return null;
        }
    }

    /// <summary>Represents a Unix domain socket that was bound to <paramref name="socketPath"/> upon initialization.</summary>
    /// <remarks>Disposing this binding will close the socket, and delete the associated .sock file.</remarks>
    /// <param name="socket">The <see cref="Socket"/> object that was bound.</param>
    /// <param name="socketPath">The path on disk to <paramref cref="socket"/>.</param>
    internal sealed class UnixSocketBinding(Socket socket, string socketPath) : IDisposable
    {
        /// <summary> The <see cref="Socket"/> object that was bound. </summary>
        public Socket Socket { get; } = socket;
        
        /// <summary> The path on disk to <see cref="Socket"/>. </summary>
        public string SocketPath { get; } = socketPath;

        /// <summary> Disposes of the bound <see cref="Socket"/> object, then deletes its associated <see cref="SocketPath"/>. </summary>
        public void Dispose()
        {
            Socket.Dispose();

            try { File.Delete(SocketPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary> Creates a Unix domain socket bound to a path inside <see cref="RootDirectory"/>. </summary>
    /// <param name="name">The filename to use for the socket, if not provided, a GUID is used.</param>
    /// <param name="listen">Whether or not to call <see cref="Socket.Listen(int)"/> after a successful binding.</param>
    /// <returns>A <see cref="UnixSocketBinding"/> containing <see cref="UnixSocketBinding.Socket"/> and <see cref="UnixSocketBinding.SocketPath"/>.</returns>
    /// <remarks>
    /// Unix domain sockets are not the same as network sockets.
    /// Domain sockets are bound to a filesystem path, not a TCP localhost/port.
    /// </remarks>
    /// <exception cref="PlatformNotSupportedException"/>
    /// <exception cref="ArgumentException"/>
    /// <exception cref="IOException"/>
    [SupportedOSPlatform("freebsd")]
    [SupportedOSPlatform("osx")]
    [SupportedOSPlatform("linux")]
    public UnixSocketBinding CreateDomainSocketUnix(string? name = null, bool listen = true)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS() && !OperatingSystem.IsFreeBSD())
        {
            throw new PlatformNotSupportedException(
                $"Unix domain sockets are not supported on {RuntimeInformation.OSDescription}.");
        }

        var socketName = name ?? $"socket-{Guid.NewGuid():N}.sock";
        
        // Rejecting empty paths, relative or multi-segment paths.
        if (socketName.Length == 0 ||
            !socketName.EndsWith(".sock") ||
            socketName is "." or ".." ||
            socketName.Contains(Path.DirectorySeparatorChar) ||
            socketName.Contains(Path.AltDirectorySeparatorChar))
        {
            throw new ArgumentException(
                "The provided socket name must contain only a filename ending with '.sock'.",
                nameof(name));
        }

        var socketPath = Path.Combine(RootDirectory, socketName);

        if (Path.Exists(socketPath)) {
            throw new IOException($"A file or socket already exists at '{socketPath}'.");
        }

        // On Unix-Like and Linux Machines, sun_path accounts for a NUL terminator.
        // sun_path is 108 bytes on Linux and 104 on macOS/FreeBSD.
        var minLength = 6; // a.sock is 6 chars/bytes
        var maxLength = OperatingSystem.IsLinux() ? 107 : 103;
        var socketLength = Encoding.UTF8.GetByteCount(socketPath);

        var isTooShort = socketLength < minLength;
        var isTooLong = socketLength > maxLength;

        if (isTooLong || isTooShort)
        {
            var error = isTooLong ? "too long" : "too short";
            throw new IOException(
                string.Join(Environment.NewLine, [
                    $"Socket path is {error}, expected a length between {minLength} and {maxLength}, received {socketLength}.",
                    $"Path: {socketPath}"
                ])
            );
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(socketPath));

            if (listen) { socket.Listen(backlog: 1); }

            return new UnixSocketBinding(socket, socketPath);
        }

        catch
        {
            socket.Dispose();

            try { File.Delete(socketPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            throw;
        }
    }


    /// <summary> Creates a named pipe inside <see cref="RootDirectory"/> at <paramref name="pipeName"/>. </summary>
    /// <param name="name">The named pipe's file name.</param>
    /// <returns>The absolute path of the newly created pipe on success, otherwise an <c>InvalidOperationException</c> is thrown.</returns>
    /// <exception cref="InvalidOperationException"/>
    [SupportedOSPlatform("freebsd")]
    [SupportedOSPlatform("osx")]
    [SupportedOSPlatform("linux")]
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