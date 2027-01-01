using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary> Reservation rules that are decided by text, so the ones for Windows and WSL can be checked from any host. </summary>
public sealed class ReservedPathRuleTests
{
    [Theory]
    [InlineData(@"\\localhost\C$\Windows", @"C:\Windows")]
    [InlineData(@"\\LOCALHOST\c$\Windows\System32", @"c:\Windows\System32")]
    [InlineData(@"\\127.0.0.1\C$\Windows", @"C:\Windows")]
    [InlineData(@"\\127.8.9.1\C$\Windows", @"C:\Windows")]
    [InlineData(@"\\--1.ipv6-literal.net\C$\Windows", @"C:\Windows")]
    [InlineData(@"\\MYPC\C$\Windows", @"C:\Windows")]
    [InlineData(@"\\mypc.corp.example\C$\Windows", @"C:\Windows")]
    [InlineData("//localhost/C$/Windows", @"C:\Windows")]
    [InlineData(@"\\localhost\C$", @"C:\")]
    [InlineData(@"\\localhost\ADMIN$", @"C:\Windows")]
    [InlineData(@"\\localhost\admin$\System32", @"C:\Windows\System32")]
    [InlineData(@"\\MYPC2\C$\Windows", null)]
    [InlineData(@"\\fileserver\C$\Windows", null)]
    [InlineData(@"\\10.0.0.1\C$\Windows", null)]
    [InlineData(@"\\localhost\share\Windows", null)]
    [InlineData(@"C:\Windows", null)]
    public void LocalizeAdminShare_Recognizes_This_Machine(string path, string? expected) =>
        Assert.Equal(expected, LocalizeWindowsAdminShare(path, "MYPC", @"C:\Windows"));

    [Theory]
    [InlineData("/mnt/c/Windows", true)]
    [InlineData("/mnt/c/WINDOWS/System32", true)]
    [InlineData("/mnt/C/windows", true)]
    [InlineData("/mnt/c/Windows./System32", true)]
    [InlineData("/mnt/c/Windows:stream", true)]
    [InlineData("/mnt/c/Program Files/x", true)]
    [InlineData("/mnt/d/ProgramData", true)]
    [InlineData("/mnt/wslg/x", true)]
    [InlineData("/init", true)]
    [InlineData("/mnt/c", false)]
    [InlineData("/mnt/c/", false)]
    [InlineData("/mnt/c/Users/me/Windows", false)]
    [InlineData("/mnt/c/Windows.old", false)]
    [InlineData("/mnt/data/Windows", false)]
    [InlineData("/home/c/Windows", false)]
    public void Wsl_Drive_Mounts_Are_Matched_Like_Windows(string path, bool expected) =>
        Assert.Equal(expected, IsReservedWslPath(path, "/mnt/"));

    [Fact]
    public void Wsl_Mount_Root_Is_Configurable()
    {
        Assert.True(IsReservedWslPath("/c/Windows", "/"));
        Assert.False(IsReservedWslPath("/mnt/c/Windows", "/"));

        using var scratch = new ScratchSpace();

        Assert.Equal("/mnt/", ReadWslMountRootProperty(
            Path.Combine(scratch.RootDirectory, "missing.conf"))
        );

        var config1 = scratch.CreateFile(fileName: "a.conf", content: "[network]\nroot = /wrong\n");
        ArgumentNullException.ThrowIfNull(config1);

        var config2 = scratch.CreateFile("b.conf", "[boot]\nsystemd=true\n[automount]\nenabled = true\nroot = /win\n");
        ArgumentNullException.ThrowIfNull(config2);

        var config3 = scratch.CreateFile("c.conf", "[automount]\nroot=/\n");
        ArgumentNullException.ThrowIfNull(config3);

        Assert.Equal("/mnt/", ReadWslMountRootProperty(config1));
        Assert.Equal("/win/", ReadWslMountRootProperty(config2));
        Assert.Equal("/", ReadWslMountRootProperty(config3));
    }

    /// <summary> Runs on WSL only: the rule is active, and the identity checks hold on a mounted NTFS drive. </summary>
    [PlatformFact(TestPlatform.WSL)]
    public void Wsl_Mounted_Drive_Is_Reserved_And_Can_Be_Opened()
    {
        const string file = "/mnt/c/Windows/win.ini";
        Skip.IfNot(File.Exists(file), "drive C is not mounted at /mnt/c.");

        Assert.True(IsReservedPath("/mnt/c/WINDOWS/System32"));
        Assert.False(Validate(file, ValidationFlags.IsNotReserved).IsValid);

        using var opened = ValidatePathHandle(Validate(file, ValidationFlags.IsFile | ValidationFlags.IsReserved));
        Assert.True(opened.Validation.IsValid, opened.Validation.FailureReason);
    }

    /// <summary> A link is as reserved as whatever it leads to, at any depth, even if that does not exist yet. </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void A_Link_Into_A_Reserved_Directory_Is_Reserved()
    {
        using var scratch = new ScratchSpace();
        string At(string name) => Path.Combine(scratch.RootDirectory, name);

        Directory.CreateDirectory(At("real"));
        File.CreateSymbolicLink(At("direct"), "/etc/passwd");
        File.CreateSymbolicLink(At("parent"), "/etc");
        File.CreateSymbolicLink(At("chain"), "parent");
        File.CreateSymbolicLink(At("dangling"), "/etc/safepath-does-not-exist");
        File.CreateSymbolicLink(At("relative"), "real/" + string.Concat(Enumerable.Repeat("../", 30)) + "etc");
        File.CreateSymbolicLink(At("loop"), At("loop"));
        File.CreateSymbolicLink(At("harmless"), "real");

        foreach (var name in new[] { "direct", "parent", "parent/passwd", "chain/passwd", "parent/new-file", "dangling", "relative/passwd", "loop" })
        {
            Assert.False(Validate(At(name), ValidationFlags.IsNotReserved).IsValid, name);
        }

        Assert.True(Validate(At("harmless"), ValidationFlags.IsNotReserved).IsValid);
        Assert.True(Validate(At("harmless/new-file"), ValidationFlags.IsNotReserved).IsValid);
    }
}
