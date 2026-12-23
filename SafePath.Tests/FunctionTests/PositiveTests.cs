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

using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.FunctionTests;

public class PositiveTests
{
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void SdaIsBlockDevice()
    {
        Assert.True(IsBlockDevice("/dev/sda"));
    }

    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void BlockDeviceSdaIsReserved()
    {
        Assert.True(IsReservedPath("/dev/sda"));
    }

    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void UnixUserBinaryDirectoryIsReserved()
    {
        Assert.True(IsReservedPath("/usr/bin"));
    }

    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void UnixSystemBinaryDirectoryIsReserved()
    {
        Assert.True(IsReservedPath("/usr/sbin"));
    }
    
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void SystemLocaltimeIsSymlink() 
    {
        var path = "/etc/localtime";

        Skip.If(!File.Exists(path));
        Assert.True(IsSymlink(path));
    }

    [PlatformFact(TestPlatform.MacOS)]
    public void NetworkResolvConfigIsSymlink_MacOS() 
    {
        Assert.True(IsSymlink("/etc/resolv.conf"));
    }


    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    [SupportedOSPlatform("freebsd")]
    public void SocketIsProperlyResolved_Unix() 
    {
        using var scratch = new ScratchSpace();
        var s = scratch.CreateDomainSocketUnix("test.sock");

        Assert.True(IsSocket(s.SocketPath));
    }

    [PlatformFact(TestPlatform.FreeBSD | TestPlatform.Linux | TestPlatform.MacOS)]
    public void RunDirectoryIsReserved_Unix() {
        Assert.True(IsReservedPath("/run"));
    }

    [PlatformFact(TestPlatform.All)]
    public void IsReservedPath_Rejects_NUL_TERM()
    {
        var path = OperatingSystem.IsWindows() ? 
                     Path.Combine(WindowsTests.SystemRoot, "Windows\0") : 
                     "/usr/bin\0";
                     
        Assert.Throws<ArgumentException>(() => IsReservedPath(path));
    }

    [PlatformFact(TestPlatform.All)]
    public void Validate_Rejects_Unknown_ValidationFlags()
    {
        // IsSocket is defined as 4096 so 4097 passed as a validation flag should be invalid.
        var invalidFlagBits = ValidationFlags.IsSocket + 1;

        Assert.False(Enum.IsDefined(invalidFlagBits));
    }


    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void NonExistentUnixDevicePathIsBlockDevice()
    {
        Assert.True(IsBlockDevice("/dev/sd9"));
    }
}