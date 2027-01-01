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

using System.Runtime.InteropServices;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// A managed replacement for the original sanity-check.c bundled with SafePath v0.1.0.0-prerelease. <br/>
/// Used to validate <see cref="macOSLayout"/>, <see cref="FreeBsdLayout"/>, and <see cref="LinuxLayout"/> on any supported <see cref="TestPlatform"/>.    
/// </summary>
public sealed class StatLayoutTests
{
    /// <summary> S_IFREG </summary>
    private const ushort Reg = (ushort)S_IFREG;

    /// <summary> S_IFDIR </summary>
    private const ushort Dir = (ushort)S_IFDIR;

    /// <summary> A dummy device value that can be tested by both the macOS (i32) and FreeBSD (u64) layouts. </summary>
    private const uint ExampleDev = 0xDEADBEEF;

    /// <summary> A dummy inode value that is 64 bits, to validate inode is read using <c>$INODE64</c> over <c>$INODE32</c>. </summary>
    private const ulong ExampleIno = 0x0123456789ABCDEF;

    /// <summary> Octal 755 </summary>
    private const ushort OWNER_FULL_CONTROL_GROUP_OTHER_READ_WRITE = 0x1ED;

    /// <summary> Octal 644 </summary>
    private const ushort OWNER_READ_WRITE_ALL_OTHERS_READ_ONLY = 0x1A4;

    /// <summary> Octal 600 </summary>
    private const ushort OWNER_READ_OTHERS_NONE = 0x180;
    
    /// <summary> 
    /// Creates a dummy 512-byte buffer with 
    /// <paramref name="mode"/>, 
    /// <paramref name="dev"/>, and 
    /// <paramref name="ino"/> 
    /// written to the offsets specified by <paramref name="layout"/>. 
    /// </summary>
    /// <param name="layout">The <see cref="StatLayout"/> whose offets are to be tested.</param>
    /// <param name="mode">The raw mode, including type bits.</param>
    /// <param name="dev">The device value.</param>
    /// <param name="ino">The inode value.</param>
    /// <returns>A dummy 512-byte buffer used for cross-platform <see cref="StatLayout"/> validation.</returns>
    private static byte[] BuildTestBuffer(StatLayout layout, ushort mode, ulong dev, ulong ino)
    {
        var buffer = new byte[512];

        MemoryMarshal.Write(buffer.AsSpan(layout.ModeOffset), in mode);
        MemoryMarshal.Write(buffer.AsSpan(layout.InodeOffset), in ino);

        if (layout.DeviceSize == 4)
        {
            var narrow = (uint)dev;
            MemoryMarshal.Write(buffer.AsSpan(layout.DeviceOffset), in narrow);
        }

        // This will be 8.
        else { 
            MemoryMarshal.Write(buffer.AsSpan(layout.DeviceOffset), in dev); 
        }

        return buffer;
    }


    /// <summary> Prevents a regression in offset handling on macOS. <br/>
    /// The following applies: <br/>
    /// <c>st_mode</c> as a <c>UInt16</c> at offset <c>4</c>. <br/>
    /// <c>st_dev</c> as a <c>UInt32</c> before it, at offset <c>0</c>. <br/>
    /// <c>st_ino</c>as a <c>UInt64</c> at offset <c>8</c>. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void MacOSLayout_DecodesDeviceAndInode()
    {
        var modeTest = (ushort)(Reg | OWNER_READ_WRITE_ALL_OTHERS_READ_ONLY);
        var st = Decode(macOSLayout, BuildTestBuffer(macOSLayout, modeTest, ExampleDev, ExampleIno));

        Assert.Equal(modeTest, st.st_mode);
        Assert.Equal(ExampleDev, st.st_dev);
        Assert.Equal(ExampleIno, st.st_ino);
        Assert.Equal(UnixFileType.RegularFile, ToUnixFileType(st.st_mode));
    }

    /// <summary> In SafePath v0.1.0.0-prerelease, <see cref="macOSLayout"/> incorrectly used the FreeBSD inode offset. <br/>
    /// This would result in <c>st_mode</c> being incorrectly mapped to <c>st_rdev</c> on macOS. <br/>
    /// This test ensures no regression in offset behavior is pushed. </summary>
    [PlatformFact(TestPlatform.All)]
    public void MacOS_StatLayout_DoesNotRead_FreeBSD_ModeOffset()
    {
        var modeTest = (ushort)(Dir | OWNER_FULL_CONTROL_GROUP_OTHER_READ_WRITE);
        var buffer = BuildTestBuffer(macOSLayout, modeTest, ExampleDev, ExampleIno);

        // Filling the bytes between offsets 24 and 28, which is where FreeBSD keeps st_mode.
        buffer.AsSpan(FreeBsdLayout.ModeOffset, 4).Fill(0xFF);

        var mode = Decode(macOSLayout, buffer).st_mode;

        Assert.Equal(UnixFileType.Directory, ToUnixFileType(mode));
    }

    /// <summary> 
    /// On macOS 12+, the following applies:
    /// <list type="bullet"> 
    /// <item><c>st_mode</c> starts at offset 0 and ends at offset 4.</item>
    /// <item><c>st_nlink</c> starts at offset 6 and ends at offset 6.</item>
    /// </list>
    /// This test ensures <c>st_nlink</c> doesn't leak into <c>st_mode</c>. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void MacOS_st_nlink_DoesNotLeakInto_st_mode()
    {
        var modeTest = (ushort)S_IFLNK;

        var buffer = BuildTestBuffer(macOSLayout, modeTest, ExampleDev, ExampleIno);

        // Filling the buffer with two dummy bytes at offsets 6 and 7, this simulates the value of st_nlink.
        buffer.AsSpan(start: 6, length: 2)
              .Fill(0xFF);

        var actual = Decode(macOSLayout, buffer).st_mode;

        Assert.Equal(modeTest, actual);
    }

    /// <summary> 
    /// On FreeBSD 12+, the following applies:
    /// <list type="bullet">
    /// <item><c>st_dev</c> is a <c>UInt64</c> at offset <c>0</c> through <c>7</c>.</item>
    /// <item><c>st_ino</c> is a <c>UInt64</c> at offset <c>8</c> through <c>15</c>.</item>
    /// <item><c>st_nlink</c> is a <c>UInt64</c> at offset <c>16</c> through <c>23</c>.</item>
    /// <item><c>st_mode</c> is a <c>UInt16</c> at offset <c>24</c> and <c>25</c>.</item>
    /// <item><c>st_padding0</c> is a <c>UInt16</c> at offset <c>26</c> and <c>27</c>.</item>
    /// <item><c>st_uid</c> is a <c>UInt32</c> at offsets <c>28</c> through <c>31</c>.</item>
    /// </list>
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void FreeBsd_DecodesModeDeviceAndInode()
    {
        var modeTest = (ushort)(Dir | OWNER_FULL_CONTROL_GROUP_OTHER_READ_WRITE);
        var buffer = BuildTestBuffer(FreeBsdLayout, modeTest, ExampleDev, ExampleIno);
        var st = Decode(FreeBsdLayout, buffer);
        var actual = ToUnixFileType(st.st_mode);

        Assert.Equal(modeTest, st.st_mode);
        Assert.Equal(ExampleDev, st.st_dev);
        Assert.Equal(ExampleIno, st.st_ino);
        Assert.Equal(UnixFileType.Directory, actual);
    }

    /// <summary> 
    /// On FreeBSD 12+, the following applies:
    /// <list type="bullet">
    /// <item><c>st_dev</c> is a <c>UInt64</c> at offset <c>0</c> through <c>7</c>.</item>
    /// <item><c>st_ino</c> is a <c>UInt64</c> at offset <c>8</c> through <c>15</c>.</item>
    /// <item><c>st_nlink</c> is a <c>UInt64</c> at offset <c>16</c> through <c>23</c>.</item>
    /// <item><c>st_mode</c> is a <c>UInt16</c> at offset <c>24</c> and <c>25</c>.</item>
    /// <item><c>st_padding0</c> is a <c>UInt16</c> at offset <c>26</c> and <c>27</c>.</item>
    /// <item><c>st_uid</c> is a <c>UInt32</c> at offsets <c>28</c> through <c>31</c>.</item>
    /// </list>
    /// This test ensures that:
    /// <list type="bullet">
    /// <item><c>st_mode</c> does not regress from a <c>UInt16</c> at offsets <c>24</c> and <c>25</c>.</item>
    /// <item><c>st_padding0</c> at offsets <c>26</c> and <c>27</c> does not leak into <c>st_mode</c>.</item>
    /// </list> 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void FreeBsd_ModeIs2Bytes()
    {
        var modeTest = (ushort)S_IFSOCK;
        var buffer = BuildTestBuffer(FreeBsdLayout, modeTest, ExampleDev, ExampleIno);

        // Filling the buffer with two dummy bytes at offsets 26 and 27, this simulates the value of st_padding0.
        buffer.AsSpan(start: 26, length: 2).Fill(0xFF);

        var st = Decode(FreeBsdLayout, buffer);

        Assert.Equal(modeTest, st.st_mode);
    }

    /// <summary> 
    /// On FreeBSD 12+, the following applies:
    /// <list type="bullet">
    /// <item><c>st_dev</c> is a <c>UInt64</c> at offset <c>0</c> through <c>7</c>.</item>
    /// <item><c>st_ino</c> is a <c>UInt64</c> at offset <c>8</c> through <c>15</c>.</item>
    /// <item><c>st_nlink</c> is a <c>UInt64</c> at offset <c>16</c> through <c>23</c>.</item>
    /// <item><c>st_mode</c> is a <c>UInt16</c> at offset <c>24</c> and <c>25</c>.</item>
    /// <item><c>st_padding0</c> is a <c>UInt16</c> at offset <c>26</c> and <c>27</c>.</item>
    /// <item><c>st_uid</c> is a <c>UInt32</c> at offsets <c>28</c> through <c>31</c>.</item>
    /// </list>
    /// This test ensures that:
    /// <list type="bullet">
    /// <item><c>st_mode</c> does not regress from a <c>UInt16</c> at offsets <c>24</c> and <c>25</c>.</item>
    /// <item><c>st_padding0</c> at offsets <c>26</c> and <c>27</c> does not leak into <c>st_mode</c>.</item>
    /// </list> 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void FreeBsd_DeviceIs8Bytes()
    {
        // Both halves are set, so reading only 4 bytes returns a different value.
        ulong exampleDev = 0xFEDCBA98DEADBEEF;

        var buffer = BuildTestBuffer(FreeBsdLayout, Reg, exampleDev, ExampleIno);
        
        var st = Decode(FreeBsdLayout, buffer);

        Assert.Equal(exampleDev, st.st_dev);
    }

    /// <summary> 
    /// <list type="bullet"> 
    /// <item><c>stx_mask</c> is a <c>UInt32</c> at offsets <c>0</c> through <c>3</c>.</item>
    /// <item><c>stx_blksize</c> is a <c>UInt32</c> at offsets <c>4</c> through <c>7</c>.</item>
    /// <item><c>stx_attributes</c> is a <c>UInt64</c> at offsets <c>8</c> through <c>15</c>.</item>
    /// <item><c>stx_nlink</c> is a <c>UInt32</c> at offsets <c>16</c> through <c>19</c>.</item>
    /// <item><c>stx_uid</c> is a <c>UInt32</c> at offsets <c>20</c> through <c>23</c>.</item>
    /// <item><c>stx_gid</c> is a <c>UInt32</c> at offsets <c>24</c> through <c>27</c>.</item>
    /// <item><c>stx_mode</c> is a <c>UInt16</c> at offsets <c>28</c> and <c>29</c>.</item>
    /// <item><c>__spare0</c> is a <c>UInt16</c> at offsets <c>30</c> and <c>31</c>.</item>
    /// <item><c>stx_ino</c> is a <c>UInt64</c> at offsets <c>32</c> through <c>39</c>.</item>
    /// <item><c>stx_size</c> is a <c>UInt64</c> at offsets <c>40</c> through <c>47</c>.</item>
    /// <item><c>stx_blocks</c> is a <c>UInt64</c> at offsets <c>48</c> through <c>55</c>.</item>
    /// <item><c>stx_attributes_mask</c> is a <c>UInt64</c> at offsets <c>56</c> through <c>63</c>.</item>
    /// <item><c>stx_atime</c> is a <c>statx_timestamp</c> at offsets <c>64</c> through <c>79</c>.</item>
    /// <item><c>stx_btime</c> is a <c>statx_timestamp</c> at offsets <c>80</c> through <c>95</c>.</item>
    /// <item><c>stx_ctime</c> is a <c>statx_timestamp</c> at offsets <c>96</c> through <c>111</c>.</item>
    /// <item><c>stx_mtime</c> is a <c>statx_timestamp</c> at offsets <c>112</c> through <c>127</c>.</item>
    /// <item><c>stx_rdev_major</c> is a <c>UInt32</c> at offsets <c>128</c> through <c>131</c>.</item>
    /// <item><c>stx_rdev_minor</c> is a <c>UInt32</c> at offsets <c>132</c> through <c>135</c>.</item>
    /// <item><c>stx_dev_major</c> is a <c>UInt32</c> at offsets <c>136</c> through <c>139</c>.</item>
    /// <item><c>stx_dev_minor</c> is a <c>UInt32</c> at offsets <c>140</c> through <c>143</c>.</item>
    /// </list>
    /// </summary>
    /// <remarks> 
    /// This test ensures that <c>statx(2)</c> on Linux returns <c>stx_mode</c> as a <c>UInt16</c> at offsets <c>28</c> and <c>29</c> on X64 and ARM64. 
    /// </remarks>
    [PlatformFact(TestPlatform.All)]
    public void Statx_DecodesModeAndInode()
    {
        var modeTest = (ushort)(S_IFIFO | OWNER_READ_OTHERS_NONE);
        var buffer = BuildTestBuffer(LinuxLayout, modeTest, ExampleDev, ExampleIno);
        var st = Decode(LinuxLayout, buffer);

        Assert.Equal(UnixFileType.Fifo, ToUnixFileType(st.st_mode));
        Assert.Equal(ExampleDev, st.st_dev);
        Assert.Equal(ExampleIno, st.st_ino);
    }

    /// <summary> Ensures <see cref="Library"/>'s internal S_IF* constants do not experience regressions across all three supported platforms. </summary>
    /// <param name="mode">The raw <c>mode_t</c> byte.</param>
    /// <param name="expected">The <see cref="UnixFileType"/> that <paramref name="mode"/> maps to.</param>
    [Theory]
    [InlineData(0x1000, UnixFileType.Fifo)]
    [InlineData(0x2000, UnixFileType.CharacterDevice)]
    [InlineData(0x4000, UnixFileType.Directory)]
    [InlineData(0x6000, UnixFileType.BlockDevice)]
    [InlineData(0x8000, UnixFileType.RegularFile)]
    [InlineData(0xA000, UnixFileType.Symlink)]
    [InlineData(0xC000, UnixFileType.DomainSocket)]
    [InlineData(0x0000, UnixFileType.Unknown)]
    public void UnixFileType_MapCorrectlyOnAll_StatLayouts(int mode, UnixFileType expected)
    {
        StatLayout[] layouts = [macOSLayout, FreeBsdLayout, LinuxLayout];

        var modeTest = (ushort)(mode | OWNER_READ_WRITE_ALL_OTHERS_READ_ONLY);
        foreach (var layout in layouts)
        {
            var buffer = BuildTestBuffer(layout, modeTest, ExampleDev, ExampleIno);
            var st = Decode(layout, buffer);
            var actual = ToUnixFileType(st.st_mode);
            Assert.Equal(expected, actual);
        }
    }

    /// <summary> 
    /// Ensures the various static <see cref="StatLayout"/> offsets defined in <see cref="Library"/> do not experience regressions. 
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void LayoutTableMatchesTheDocumentedOffsets()
    {
        Assert.Equal(new StatLayout(macOSLayout.Name,   DeviceOffset: 0,   DeviceSize: 4, InodeOffset: 8,  ModeOffset: 4,  CreationTimeOffset: 80), macOSLayout);
        Assert.Equal(new StatLayout(FreeBsdLayout.Name, DeviceOffset: 0,   DeviceSize: 8, InodeOffset: 8,  ModeOffset: 24, CreationTimeOffset: 96), FreeBsdLayout);
        Assert.Equal(new StatLayout(LinuxLayout.Name,   DeviceOffset: 136, DeviceSize: 8, InodeOffset: 32, ModeOffset: 28, CreationTimeOffset: 80), LinuxLayout);
    }

    /// <summary> 
    /// Compares the decoded creation time with the BCL's, which proves the offset on whichever host runs this. 
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void CreationTime_Matches_The_Bcl()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("birth.txt")!;

        Assert.Equal(0, LStatManaged(file, out var st));
        Skip.If(st.st_birthtime == 0, "this file system does not record creation times.");

        var expected = (Int128)(File.GetCreationTimeUtc(file) - DateTime.UnixEpoch).Ticks * 100;

        Assert.InRange(st.st_birthtime - expected, -1_000_000_000, 1_000_000_000);
    }
}
