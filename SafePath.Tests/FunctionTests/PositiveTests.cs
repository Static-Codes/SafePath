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