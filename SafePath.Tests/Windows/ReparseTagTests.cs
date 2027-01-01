using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Windows;

/// <summary> The reparse tag rules are plain arithmetic, so they are checked on every host. </summary>
public sealed class ReparseTagTests
{
    [Theory]
    [InlineData(0xA000000Cu, true,  false, false)] // SYMLINK
    [InlineData(0xA0000003u, true,  false, false)] // MOUNT_POINT (junction)
    [InlineData(0xA000001Du, true,  false, false)] // LX_SYMLINK
    [InlineData(0x9000001Au, false, true,  false)] // CLOUD
    [InlineData(0x9000701Au, false, true,  false)] // CLOUD_7
    [InlineData(0x9000F01Au, false, true,  false)] // CLOUD_F
    [InlineData(0x80000013u, false, false, true)]  // DEDUP
    [InlineData(0x80000017u, false, false, true)]  // WOF
    [InlineData(0x8000001Eu, false, false, true)]  // STORAGE_SYNC
    [InlineData(0x9000001Cu, false, false, true)]  // PROJFS
    [InlineData(0x80000007u, false, false, true)]  // SIS
    [InlineData(0x80000023u, false, false, false)] // AF_UNIX
    [InlineData(0u,          false, false, false)]
    public void Tags_Are_Told_Apart(uint tag, bool isLink, bool isCloud, bool isTransparent)
    {
        Assert.Equal(isLink, IsLinkTag(tag));
        Assert.Equal(isCloud, IsCloudTag(tag));
        Assert.Equal(isTransparent, IsTransparentTag(tag));
    }

    [Theory]
    [InlineData(0x80000023u, UnixFileType.DomainSocket)]
    [InlineData(0x80000024u, UnixFileType.Fifo)]
    [InlineData(0x80000025u, UnixFileType.CharacterDevice)]
    [InlineData(0x80000026u, UnixFileType.BlockDevice)]
    public void Special_Tags_Have_A_File_Type(uint tag, UnixFileType expected)
    {
        Assert.True(SpecialTypeOf(FileAttributes.ReparsePoint, tag) == expected);
        Assert.True(SpecialTypeOf(FileAttributes.Normal, tag) is null);
    }
}
