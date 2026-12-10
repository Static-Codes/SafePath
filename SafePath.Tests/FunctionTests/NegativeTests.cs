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

public class NegativeTests
{
    private static readonly bool IsWindows = OperatingSystem.IsWindows();

    [SkippableFact]
    [SupportedOSPlatform("linux")]
    public void SdaIsNotSymlinkLinux()
    {
        Skip.IfNot(
            OperatingSystem.IsLinux(), 
            reason: $"{nameof(SdaIsNotSymlinkLinux)} supported on Linux machines only."
        );

        Assert.False(IsSymlink("/dev/sda"));
    }

    [SkippableFact]
    [SupportedOSPlatform("linux")]
    public void TemporaryDirectoryIsNotSymlinkLinux()
    {
        Skip.IfNot(
            OperatingSystem.IsLinux(), 
            reason: $"{nameof(TemporaryDirectoryIsNotSymlinkLinux)} supported on Linux machines only."
        );

        Assert.False(IsSymlink("/tmp/this-doesnt-exist-but-should-report-as-a-regular-file"));
    }

    
    

    [SkippableFact]
    [SupportedOSPlatform("linux")]
    public void SdaIsNotSocketLinux()
    {
        Skip.IfNot(
            OperatingSystem.IsLinux(), 
            reason: $"{nameof(SdaIsNotSocketLinux)} supported on Linux machines only."
        );

        Assert.False(IsSocket("/dev/sda"));
    }

    [SkippableFact]
    [SupportedOSPlatform("linux")]
    public void SdaIsNotPipeLinux()
    {
        Skip.IfNot(
            OperatingSystem.IsLinux(), 
            reason: $"{nameof(SdaIsNotPipeLinux)} supported on Linux machines only."
        );

        Assert.False(IsPipe("/dev/sda"));
    }

    [SkippableFact]
    [UnsupportedOSPlatform("windows")]
    public void UnixUserBinaryDirectoryIsNotBlockDeviceLinux()
    {
        Skip.IfNot(
            OperatingSystem.IsLinux(), 
            reason: $"{nameof(UnixUserBinaryDirectoryIsNotBlockDeviceLinux)} supported on Unix-like machines only."
        );
        Assert.False(IsBlockDevice("/usr/bin"));
    }
    
    [SkippableFact]
    [UnsupportedOSPlatform("windows")]
    public void OptionalDirectoryIsNotReservedUnix() 
    {
        Skip.If(IsWindows, reason: $"{nameof(OptionalDirectoryIsNotReservedUnix)} supported on Unix-like machines only.");
        Assert.False(IsReservedPath("/opt/"));
    }

    [SkippableFact]
    [UnsupportedOSPlatform("windows")]
    [UnsupportedOSPlatform("linux")]
    public void LinuxUserPulseAudioIsNotSocketUnix() 
    {
        Skip.IfNot(
            OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD(), 
            reason: $"{nameof(LinuxUserPulseAudioIsNotSocketUnix)} supported on Unix-like machines only."
        );

        Assert.False(IsSocket("/run/user/1000/pulse/native"));
    }

    [PlatformFact(TestPlatform.MacOS)]
    public void LinuxSystemDataBusIsNotSocketOnMacOS() 
    {
        Skip.IfNot(
            OperatingSystem.IsMacOS(), 
            reason: $"{nameof(LinuxSystemDataBusIsNotSocketOnMacOS)} supported on macOS machines only."
        );
        Assert.False(IsSocket("/run/dbus/system_bus_socket"));
    }
}