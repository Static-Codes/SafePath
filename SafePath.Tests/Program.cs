using Xunit;
using static SafePath.Library;

if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD()) {
    Assert.True(IsReservedPath("/dev/sda"));
    Assert.True(IsBlockDevice("/dev/sda"));
    Assert.True(IsReservedPath("/usr/bin"));
    Assert.True(IsReservedPath("/usr/sbin"));
    Assert.True(IsSymlink("/etc/localtime"));
    Assert.True(IsSymlink("/etc/resolv.conf"));
    Assert.True(IsSocket("/run/user/1000/pulse/native"));
    Assert.True(IsSocket("/run/user/1000/pulse/native"));
    Console.WriteLine("Passed.");
}