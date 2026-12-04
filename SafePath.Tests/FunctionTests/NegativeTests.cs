
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.FunctionTests;

public class NegativeTests
{
    private static readonly bool IsWindows = OperatingSystem.IsWindows();
    [SkippableFact]
    public void SdaIsNotSymlink()
    {
        Skip.If(IsWindows, reason: $"{nameof(SdaIsNotSymlink)} supported on Unix-like machines only.");
        Assert.False(IsSymlink("/dev/sda"));
    }

    [SkippableFact]
    public void SdaIsNotSocket()
    {
        Skip.If(IsWindows, reason: $"{nameof(SdaIsNotSocket)} supported on Unix-like machines only.");
        Assert.False(IsSocket("/dev/sda"));
    }

    [SkippableFact]
    public void SdaIsNotPipe()
    {
        Skip.If(IsWindows, reason: $"{nameof(SdaIsNotSocket)} supported on Unix-like machines only.");
        Assert.False(IsPipe("/dev/sda"));
    }

    [SkippableFact]
    public void UnixUserBinaryDirectoryIsNotBlockDevice()
    {
        Skip.If(IsWindows, reason: $"{nameof(UnixUserBinaryDirectoryIsNotBlockDevice)} supported on Unix-like machines only.");
        Assert.False(IsBlockDevice("/usr/bin"));
    }
    
    [SkippableFact]
    public void UnixOptionalDirectoryIsNotReserved() 
    {
        Skip.If(IsWindows, reason: $"{nameof(UnixOptionalDirectoryIsNotReserved)} supported on Unix-like machines only.");
        Assert.False(IsReservedPath("/opt/"));
    }

    [SkippableFact]
    public void UnixNetworkResolvConfigIsSymlink() 
    {
        Skip.If(IsWindows, reason: $"{nameof(UnixNetworkResolvConfigIsSymlink)} supported on Unix-like machines only.");
        Assert.True(IsSymlink("/etc/resolv.conf"));
    }

    [SkippableFact]
    public void UserPulseAudioIsSocket() 
    {
        Skip.If(IsWindows, reason: $"{nameof(UserPulseAudioIsSocket)} supported on Unix-like machines only.");
        Assert.True(IsSocket("/run/user/1000/pulse/native"));
    }

    [SkippableFact]
    public void SystemDataBusIsSocket() 
    {
        Skip.If(IsWindows, reason: $"{nameof(SystemDataBusIsSocket)} supported on Unix-like machines only.");
        Assert.True(IsSocket("/run/dbus/system_bus_socket"));
    }

    [SkippableFact]
    public void LinuxSystemDataBusIsNotSocketOnMacOS() 
    {
        Skip.IfNot(OperatingSystem.IsMacOS(), reason: $"{nameof(LinuxSystemDataBusIsNotSocketOnMacOS)} supported on macOS machines only.");
        Assert.False(IsSocket("/run/dbus/system_bus_socket"));
    }
}