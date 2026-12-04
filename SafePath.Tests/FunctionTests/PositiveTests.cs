
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.FunctionTests;

public class PositiveTests
{
    private static readonly bool IsWindows = OperatingSystem.IsWindows();
    [Fact]
    public void SdaIsBlockDevice()
    {
        Assert.True(IsBlockDevice("/dev/sda"));
    }

    [Fact]
    public void BlockDeviceSdaIsReserved()
    {
        Assert.True(IsReservedPath("/dev/sda"));
    }

    [Fact]
    public void UnixUserBinaryDirectoryIsReserved()
    {
        Assert.True(IsReservedPath("/usr/bin"));
    }

    [Fact]
    public void UnixSystemBinaryDirectoryIsReserved()
    {
        Assert.True(IsReservedPath("/usr/sbin"));
    }
    
    [SkippableFact]
    public void SystemLocaltimeIsSymlink() 
    {
        Skip.If(IsWindows, reason: $"{nameof(SystemLocaltimeIsSymlink)} supported on Unix-like machines only.");
        Assert.True(IsSymlink("/etc/localtime"));
    }

    [SkippableFact]
    public void UnixNetworkResolvConfigIsSymlink() 
    {
        Skip.If(IsWindows, reason: $"{nameof(UnixNetworkResolvConfigIsSymlink)} supported on Unix-like machines only.");
        Assert.True(IsSymlink("/etc/resolv.conf"));
    }

    [SkippableFact]
    public void LinuxUserPulseAudioIsSocket() 
    {
        Skip.IfNot(OperatingSystem.IsLinux(), reason: $"{nameof(LinuxUserPulseAudioIsSocket)} supported on Unix-like machines only.");
        Assert.True(IsSocket("/run/user/1000/pulse/native"));
    }

    [SkippableFact]
    public void LinuxRunDirectoryIsReserved()
    {
        Skip.IfNot(OperatingSystem.IsLinux(), reason: $"{nameof(LinuxRunDirectoryIsReserved)} supported on Linux Machines only.");
    }

    [SkippableFact]
    public void NonExistentUnixDevicePathIsBlockDevice()
    {
        Skip.If(IsWindows, reason: $"{nameof(NonExistentUnixDevicePathIsBlockDevice)} supported on Unix-like machines only.");
        Assert.True(IsBlockDevice("/dev/sd9"));
    }
}