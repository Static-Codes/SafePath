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