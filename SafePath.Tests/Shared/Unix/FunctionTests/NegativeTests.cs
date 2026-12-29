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

namespace SafePath.Tests.Shared.Unix.FunctionTests;

public class NegativeTests
{
    [PlatformFact(TestPlatform.Linux)]
    [SupportedOSPlatform("linux")]
    public void SdaIsNotSymlinkLinux() => Assert.False(IsSymlink("/dev/sda"));

    [PlatformFact(TestPlatform.Linux)]
    [SupportedOSPlatform("linux")]
    public void TemporaryDirectoryIsNotSymlinkLinux() => Assert.False(IsSymlink("/tmp/this-doesnt-exist-but-should-report-as-a-regular-file"));

    [PlatformFact(TestPlatform.Linux)]
    [SupportedOSPlatform("linux")]
    public void SdaIsNotSocketLinux() => Assert.False(IsSocket("/dev/sda"));

    [PlatformFact(TestPlatform.Linux)]
    [SupportedOSPlatform("linux")]
    public void SdaIsNotPipeLinux() => Assert.False(IsPipe("/dev/sda"));

    [PlatformFact(TestPlatform.Linux)]
    [UnsupportedOSPlatform("windows")]
    public void UnixUserBinaryDirectoryIsNotBlockDeviceLinux() => Assert.False(IsBlockDevice("/usr/bin"));
    
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OptionalDirectoryIsNotReservedUnix() => Assert.False(IsReservedPath("/opt/"));

    [PlatformFact(TestPlatform.MacOS)]
    public void LinuxUserPulseAudioIsNotSocketMacOS() => Assert.False(IsSocket("/run/user/1000/pulse/native"));

    [PlatformFact(TestPlatform.FreeBSD)]
    public void UnixNetworkResolvConfigIsNotSymlink_FreeBSD() => Assert.False(IsSymlink("/etc/resolv.conf"));
    

    [PlatformFact(TestPlatform.MacOS)]
    public void LinuxSystemDataBusIsNotSocketOnMacOS() => Assert.False(IsSocket("/run/dbus/system_bus_socket"));
}