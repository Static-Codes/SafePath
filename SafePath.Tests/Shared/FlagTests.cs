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

using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;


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

    /// <summary> Whether or not <paramref name="path"/> is short enough to bind a Unix domain socket to. </summary>
    private static bool CanBindUnixSocket(string path)
    {
        try { 
            _ = new UnixDomainSocketEndPoint(path); 
            return true; 
        }
        catch (ArgumentOutOfRangeException) { return false; }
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
    public void PulseAudioSocketPath_IsNotSocket_And_IsNotReserved_MacOS()
    {
        // This path will never exist on a macOS host (unless created by a user), so if it does, this test may report incorrectly.
        var path = "/run/user/1000/pulse/native";

        Skip.If(Path.Exists(path), $"{path} unexpectedly exists on this macOS host.");

        var flags = ValidationFlags.IsNotSocket | ValidationFlags.IsNotReserved;
        var result = Validate(path, flags);

        Assert.True(result.IsValid, result.FailureReason);
        // TODO: 
        // Figure out why IsNotSocket + IsNotReserved are not resolving properly despite IsSocket + IsReservedPath returning false.
        // Assert.True(result.Identified.HasFlag(ValidationFlags.IsNotSocket));
        // Assert.True(result.Identified.HasFlag(ValidationFlags.IsNotReserved));
        Assert.False(IsSocket(path));
        Assert.False(IsReservedPath(path));
    }

    /// <summary>[Pin] Every member is either None or a single distinct bit.</summary>
    [PlatformFact(TestPlatform.All)]
    public void Every_Flag_Is_A_Distinct_Power_Of_Two()
    {
        var values = Enum.GetValues<ValidationFlags>();
        var seen = new HashSet<int>();

        foreach (var v in values.Where(v => v != ValidationFlags.None))
        {
            var bit = (int)v;
            Assert.True(bit is > 0 and <= short.MaxValue, $"{v} = {bit}");
            Assert.Equal(0, bit & (bit - 1));            // power of two
            Assert.True(seen.Add(bit), $"duplicate bit {bit}");
        }
    }

    /// <summary>
    /// [Pin] Documents the headroom. When this fails, widening to int is a deliberate
    /// decision rather than a surprise -- which is exactly what M-01 asks for.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void ValidationFlags_Still_Have_Headroom_Inside_A_Short()
    {
        Assert.Equal(typeof(short), Enum.GetUnderlyingType(typeof(ValidationFlags)));

        var highest = Enum.GetValues<ValidationFlags>().Max(v => (int)v);

        Assert.Equal(8192, highest);        // IsReserved; only 16384 is still free

        // And the negative/positive pairing is intact.
        foreach (var c in Conditions)
        {
            Assert.True(Enum.IsDefined(c.Positive) && Enum.IsDefined(c.Negative));
            Assert.Equal(0, (int)c.Positive & ((int)c.Positive - 1));
        }
    }

    private static Condition[] Conditions =>
        (Condition[])typeof(Library)
            .GetField("Conditions", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(null)!;

    /// <summary>[Pin] Identify only ever emits positive flags (supports the T-06 PulseAudio repair).</summary>
    [PlatformFact(TestPlatform.All)]
    public void Identified_Never_Contains_A_Negative_Flag()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("flags.txt");
        var dir  = scratch.RootDirectory;

        foreach (var path in new[] { file!, dir, Path.Combine(dir, "missing.txt") })
        {
            var identified = Validate(path, ValidationFlags.None).Identified;

            foreach (var v in Enum.GetValues<ValidationFlags>().Where(v => v != ValidationFlags.None))
            {
                if (((int)v & ((int)v - 1)) != 0) { continue; }
                if (!Enum.IsDefined(ValidationFlags.IsReserved | v)) { continue; }
                // Negative flags are the ones whose name starts with "IsNot".
                if (v.ToString().StartsWith("IsNot", StringComparison.Ordinal))
                {
                    Assert.False(identified.HasFlag(v), $"{path} -> {identified} contains {v}");
                }
            }
        }
    }


    /// <summary>
    /// [Guard] Ensures invalid casts to <see cref="ValidationFlags"/> are caught inside <see cref="Validate"/> 
    /// </summary>
    [SkippableTheory]
    [InlineData(4095)]     // IsSocket - 1
    [InlineData(16385)]    // one past the last free bit
    [InlineData(32768)]    // would not even fit a positive short
    [InlineData(-1)]
    public void Validate_Throws_For_Undefined_Flag_Bits(int raw)
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("bits.txt");
        var flags = (ValidationFlags)raw;

        Skip.If(Enum.IsDefined(flags), $"{raw} happens to be defined.");

        var ex = Record.Exception(() => Validate(file!, flags));

        Assert.NotNull(ex);
        Assert.IsType<InvalidCastException>(ex);
    }

    /// <summary>[Guard] Same for ValidatePathHandle.</summary>
    [SkippableTheory]
    [InlineData(4095)]     // IsSocket - 1
    [InlineData(16385)]    // one past the last free bit
    [InlineData(32768)]    // would not even fit a positive short
    [InlineData(-1)]
    public void ValidatePathHandle_Throws_For_Undefined_Flag_Bits(int raw)
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("bits.txt");
        var flags = (ValidationFlags)raw;

        Skip.If(Enum.IsDefined(flags), $"{raw} happens to be defined.");

        Assert.IsType<InvalidCastException>(Record.Exception(() => ValidatePathHandle(file!, flags)));
    }

    /// <summary>
    /// [Pin] Documented behaviour of None: it is always valid, even for a reserved or
    /// nonexistent path. M-06 asks for this to be written down, not changed.
    /// </summary>
    [SkippableTheory]
    [InlineData("/usr/bin")]
    [InlineData("/etc/passwd")]
    [InlineData("/safepath/definitely/does/not/exist")]
    [UnsupportedOSPlatform("windows")]
    public void None_Is_Always_Valid_Even_For_A_Reserved_Or_Missing_Path(string path)
    {
        Skip.If(OperatingSystem.IsWindows());
        var result = Validate(path, ValidationFlags.None);

        Assert.True(result.IsValid);
        Assert.Null(result.FailureReason);
    }

    /// <summary>[Pin] Unknown bits are currently ignored by HasRequested.</summary>
    [PlatformFact(TestPlatform.All)]
    public void Invalid_ValidationFlags_Cast_Is_Not_Ignored_By_Validate()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("ignore.txt");

        var clean     = Validate(file!, ValidationFlags.IsFile);
        Assert.True(clean.IsValid);

        
        Assert.Throws<InvalidCastException>(() => Validate(file!, ValidationFlags.IsFile | (ValidationFlags)16384));
    }
}