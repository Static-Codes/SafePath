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

namespace SafePath.Tests;

using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using Xunit;
using static SafePath.Library;


public class FlagTests
{
    
    [PlatformFact(TestPlatform.FreeBSD | TestPlatform.MacOS)]
    public void UserBinaryDirectoryIsNotFileOrSymlink_Unix()
    {
        var path = "/usr/bin";
        var flags = ValidationFlags.IsNotFile | ValidationFlags.IsNotSymlink;
        var result = Validate(path, flags);

        Assert.True(result.IsValid, result.FailureReason);
    }

    [PlatformFact(TestPlatform.FreeBSD | TestPlatform.MacOS)]
    public void UserBinaryDirectory_IsADirectoryAndIsReserved_Unix()
    {
        var path = "/usr/bin";
        var flags = ValidationFlags.IsDirectory | ValidationFlags.IsReserved;
        var result = Validate(path, flags);

        Assert.True(result.IsValid, result.FailureReason);
    }

    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void Socket_In_UserTempDirectory_IsProperlyClassified_Unix()
    {
        using var scratch = new ScratchSpace();
        
        var socketPath = Path.Combine(
            scratch.RootDirectory,
            $"socket{Guid.NewGuid():N}"[..10] + ".sock"
        );

        var pathTooLong = Encoding.UTF8.GetByteCount(socketPath) > 100;

        var reason = $"$TMPDIR returned a path longer than 100 characters, so a Unix socket can't be bound.{Environment.NewLine}Path: ({socketPath}).";

        Skip.If(pathTooLong, reason);

        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(socketPath));

            var flags = ValidationFlags.IsSocket | ValidationFlags.IsNotReserved;
            var result = Validate(socketPath, flags);

            Assert.True(result.IsValid, result.FailureReason);
        }
        // This likely isnt needed since ScratchSpace is disposable.
        finally { File.Delete(socketPath); }
    }

    /// <summary>
    /// <see cref="UnixDomainSocketEndPoint"/> takes a path between 1 - <c>sun_path</c> characters in length. <br/>
    /// Therefore a path with a length of <c>sun_path</c> + 1 should be rejected. <br/>
    /// <c>Unix</c> defines <c>sun_path</c> as <c>104</c>, and <c>Linux</c> defines it as <c>108</c>.
    /// </summary>
    /// <remarks>
    /// FreeBSD: https://man.freebsd.org/cgi/man.cgi?query=unix&amp;sektion=4#:~:text=char%20sun%5Fpath%5B104%5D%3B
    /// MacOS: https://man.freebsd.org/cgi/man.cgi?query=unix&amp;apropos=0&amp;sektion=4&amp;manpath=macOS+12.7.3&amp;format=html#:~:text=char%20sun%5Fpath%5B104%5D%3B
    /// Linux: https://www.man7.org/linux/man-pages/man7/unix.7.html#:~:text=On%20Linux%2C%20sun%5Fpath%20is%20108%20bytes%20in%20size
    /// </remarks>

    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void OverflowedSocketNameIsRejected_Unix()
    {
        using var scratch = new ScratchSpace();
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        var totalLengthRequired = OperatingSystem.IsLinux() ? 108 : 104;
        var fileExtension = ".sock";

        var socketPathBuilder = new StringBuilder();
        socketPathBuilder.Append(scratch.RootDirectory);
        socketPathBuilder.Append('/');

        var lengthToFill = totalLengthRequired - socketPathBuilder.Length - fileExtension.Length;

        for (int i = 0; i < lengthToFill; i++) { socketPathBuilder.Append('a'); }

        socketPathBuilder.Append(fileExtension);

        var socketPath = socketPathBuilder.ToString();

        var shortPath = $"/tmp/sp{Guid.NewGuid():N}"[..20] + ".s";
        Assert.True(CanBindUnixSocket(shortPath));

        socket.Bind(new UnixDomainSocketEndPoint(shortPath));

        File.Move(shortPath, socketPath);

        Assert.True(socketPath.Length >= totalLengthRequired);
        Assert.False(CanBindUnixSocket(socketPath));
        Assert.Equal(UnixFileType.DomainSocket, GetUnixFileType(socketPath));

        var result = Validate(socketPath, ValidationFlags.IsSocket);

        Assert.True(result.Identified.HasFlag(ValidationFlags.IsSocket));
        Assert.True(result.IsValid, result.FailureReason);
    }


    /// <summary>
    /// PulseAudio is not supported on the Darwin kernel. <br/>
    /// This test ensures a PulseAudio socket is tagged with <see cref="ValidationFlags.IsNotSocket"/>, while still receiving the flag <see cref="ValidationFlags.IsNotReserved"/> (through <see cref="UnixReservedPaths"/>).
    /// </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void PulseAudioSocketPath_IsNotSocket_But_IsReserved_MacOS()
    {
        var path = "/run/user/1000/pulse/native";

        // Guards against the test passing/failing vacuously on a host where this path really exists.
        Skip.If(Path.Exists(path), $"{path} unexpectedly exists on this macOS host.");

        var flags = ValidationFlags.IsNotSocket | ValidationFlags.IsReserved;
        var result = Validate(path, flags);

        Assert.True(result.IsValid, result.FailureReason);
        Assert.False(result.Identified.HasFlag(ValidationFlags.IsSocket));
        Assert.True(result.Identified.HasFlag(ValidationFlags.IsReserved));
    }
}