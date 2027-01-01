using SafePath.Tests.Windows;
using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;
using static SafePath.Tests.Shared.ValidatePathHandleTests;

/// Needs a test added for UnixFileType support on Windows through <see cref="WindowsHandleInfo.SpecialType"/>
namespace SafePath.Tests.Shared;

/// <summary>
/// Audit M-02: CharacterDevice is mapped by ToUnixFileType but has no flag, and
/// IsBlockDevice/IsBlockDevice-flag are true for anything under /dev/.
/// Audit M-09: GetTargetFileType re-resolves and only reports file or directory.
/// Audit L-01: Identify uses a culture-sensitive StartsWith("/dev/"), IsBlockDevice uses Ordinal.
/// Audit L-09: hardlinks (st_nlink > 1) are accepted.
/// </summary>
public sealed class UnixFileTypeTests
{
    /// <summary>[Pin] A symlink to a directory reports IsDirectory.</summary>
    [SkippableTheory]
    [InlineData(UnixFileType.RegularFile)]
    [InlineData(UnixFileType.Directory)]
    [UnsupportedOSPlatform("windows")]
    public void Symlink_Target_Type_Is_Reported(UnixFileType type)
    {
        Skip.If(OperatingSystem.IsWindows());

        using var scratch = new ScratchSpace();
        
        string? target = type switch
        {
            UnixFileType.RegularFile => scratch.CreateFile("file.txt"),
            UnixFileType.Directory => Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "dir")).FullName,
            _ => throw new InvalidOperationException(
                $"Invalid UnixFileType provided to InlineData for {nameof(Symlink_Target_Type_Is_Reported)}"
            )
        };

        var link = Path.Combine(scratch.RootDirectory, "link");
        
        LiveTests.CreateSymlink_Or_SkipCall(
            link, 
            target!, 
            isDirectory: type is UnixFileType.Directory
        );

        var shouldSkip = !File.Exists(link) && !Directory.Exists(link);

        Skip.If(shouldSkip, $"Failed to create a symlink in {nameof(Symlink_Target_Type_Is_Reported)}");

        var identified = Validate(link, ValidationFlags.None).Identified;

        Assert.Equal(type is UnixFileType.RegularFile,      identified.HasFlag(ValidationFlags.IsFile));
        Assert.Equal(type is UnixFileType.Directory,        identified.HasFlag(ValidationFlags.IsDirectory));
        Assert.True(identified.HasFlag(ValidationFlags.IsSymlink));
    }

    /// <summary>
    /// [Pin] M-09: a symlink to a FIFO reports IsSymlink but NOT IsPipe, because
    /// GetTargetFileType only ever returns Directory or RegularFile.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("freebsd")]
    [SupportedOSPlatform("macos")]
    [UnsupportedOSPlatform("windows")]
    public void Symlink_To_A_Fifo_Does_Not_Report_IsPipe()
    {
        using var scratch = new ScratchSpace();
        var fifo = scratch.CreateNamedPipeUnix("target-pipe");
        var link = Path.Combine(scratch.RootDirectory, "link-to-pipe");
        LiveTests.CreateSymlink_Or_SkipCall(link, fifo);
        Skip.If(!File.Exists(link), "mklink requires elevation.");

        var identified = Validate(link, ValidationFlags.None).Identified;

        Assert.True(identified.HasFlag(ValidationFlags.IsSymlink));
        Assert.False(identified.HasFlag(ValidationFlags.IsPipe));   // Guard once M-09 lands
        Assert.False(identified.HasFlag(ValidationFlags.IsFile));
    }

    /// <summary>[Pin] M-09: same for a domain socket.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void Symlink_To_A_Socket_Does_Not_Report_IsSocket()
    {
        using var scratch = new ScratchSpace();
        var socketPath = Path.Combine(scratch.RootDirectory, "s.sock");
        Skip.If(
            condition: System.Text.Encoding.UTF8.GetByteCount(socketPath) > 100, 
            reason: "the temporary directory's path is too long for a socket."
        );

        using var socket = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
        socket.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(socketPath));

        var link = Path.Combine(scratch.RootDirectory, "link-to-sock");
        LiveTests.CreateSymlink_Or_SkipCall(link, socketPath);
        Skip.If(!File.Exists(link), "mklink requires elevation.");

        var identified = Validate(link, ValidationFlags.None).Identified;

        Assert.True(identified.HasFlag(ValidationFlags.IsSymlink));
        Assert.False(identified.HasFlag(ValidationFlags.IsSocket));
    }

    /// <summary>[Pin] A dangling symlink resolves to UnixFileType.None for the target type.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void Dangling_Symlink_Target_Type_Is_None()
    {
        using var scratch = new ScratchSpace();
        var link = Path.Combine(scratch.RootDirectory, "dangling");
        LiveTests.CreateSymlink_Or_SkipCall(link, Path.Combine(scratch.RootDirectory, "nowhere"));

        var identified = Validate(link, ValidationFlags.None).Identified;

        Assert.True(identified.HasFlag(ValidationFlags.IsSymlink));
        Assert.False(identified.HasFlag(ValidationFlags.IsFile));
        Assert.False(identified.HasFlag(ValidationFlags.IsDirectory));
    }

    /// <summary>
    /// [Pin] A character device outside /dev carries no flag at all, so a caller asking for
    /// IsNotFile | IsNotDirectory | IsNotSocket | IsNotPipe | IsNotBlockDevice is satisfied.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void CharacterDevice_Outside_Dev_Carries_No_Flag()
    {
        using var scratch = new ScratchSpace();
        var node = Path.Combine(scratch.RootDirectory, "mychar");

        var success = Win32DriveUtilities.TryRunProcess("mknod", $"{node} c 1 3");

        Skip.If(!success, $"mknod exited with {false}; CAP_MKNOD is required.");

        try
        {
            Assert.Equal(UnixFileType.CharacterDevice, GetUnixFileType(node));

            var identified = Validate(node, ValidationFlags.None).Identified;

            Assert.False(identified.HasFlag(ValidationFlags.IsFile));
            Assert.False(identified.HasFlag(ValidationFlags.IsDirectory));
            Assert.False(identified.HasFlag(ValidationFlags.IsPipe));
            Assert.False(identified.HasFlag(ValidationFlags.IsSocket));
            Assert.False(identified.HasFlag(ValidationFlags.IsBlockDevice));

            // The audit's claim: a "reject everything dangerous" caller is satisfied.
            var all = ValidationFlags.IsNotFile | ValidationFlags.IsNotDirectory
                    | ValidationFlags.IsNotPipe | ValidationFlags.IsNotSocket
                    | ValidationFlags.IsNotBlockDevice | ValidationFlags.IsNotSymlink;

            Assert.True(Validate(node, all).IsValid);

            // Only ValidatePathHandle catches it, and only because it is not S_IFREG.
            using var handle = ValidatePathHandle(node, ValidationFlags.None);
            Assert.Null(handle.Handle);
            Assert.Contains("CharacterDevice", handle.Validation.FailureReason!, StringComparison.Ordinal);
        }
        finally { File.Delete(node); }
    }

    /// <summary>[Pin] M-02: /dev/shm is an ordinary tmpfs file yet reports IsBlockDevice.</summary>
    [PlatformFact(TestPlatform.Linux)]
    public void DevShm_File_Is_Labelled_A_BlockDevice()
    {
        Skip.IfNot(Directory.Exists("/dev/shm"), "/dev/shm is not mounted.");

        var path = "/dev/shm/safepath-" + Guid.NewGuid().ToString("N");
        File.WriteAllText(path, "x");

        try
        {
            Assert.Equal(UnixFileType.RegularFile, GetUnixFileType(path));
            Assert.True(IsBlockDevice(path));
            Assert.True(IsReservedPath(path));
            Assert.True(Validate(path, ValidationFlags.IsBlockDevice).IsValid);
            Assert.False(Validate(path, ValidationFlags.IsNotBlockDevice).IsValid);
        }
        finally { File.Delete(path); }
    }

    /// <summary>[Pin] M-02: /dev/pts/* pseudo-terminals are character devices, not block devices.</summary>
    [PlatformFact(TestPlatform.Linux)]
    public void DevPts_Entry_Is_A_CharacterDevice_Labelled_As_A_BlockDevice()
    {
        Skip.IfNot(Directory.Exists("/dev/pts"), "/dev/pts is not mounted.");

        var entry = Directory.EnumerateFiles("/dev/pts").FirstOrDefault();
        Skip.If(entry is null, "/dev/pts is empty.");

        Assert.Equal(UnixFileType.CharacterDevice, GetUnixFileType(entry!));
        Assert.True(IsBlockDevice(entry!));
    }

    /// <summary>[Pin] The control case from LiveTests, restated so the /dev rules are in one place.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void DevNull_Is_A_CharacterDevice_And_Reports_As_A_BlockDevice()
    {
        Assert.Equal(UnixFileType.CharacterDevice, GetUnixFileType("/dev/null"));
        Assert.True(IsBlockDevice("/dev/null"));
        Assert.True(IsReservedPath("/dev/null"));
        Assert.False(IsPipe("/dev/null"));
        Assert.False(IsSocket("/dev/null"));
    }


    /// <summary>
    /// [Guard] L-01. The ignorable character must sit INSIDE the match window for the two
    /// comparers to diverge. IsBlockDevice uses Ordinal; Identify uses the current culture.
    /// </summary>
    [SkippableTheory]
    [InlineData("/dev\u00AD/sda")]    // SOFT HYPHEN
    [InlineData("/dev\u200B/sda")]    // ZERO WIDTH SPACE
    [InlineData("/dev\u180E/sda")]    // MONGOLIAN VOWEL SEPARATOR
    [InlineData("/dev\u200C/sda")]    // ZWNJ
    public void Dev_Prefix_Ignorable_Characters_Arent_A_Match(string path)
    {
        Skip.If(OperatingSystem.IsWindows());

        // The discriminator: does the current culture actually ignore the character?
        var cultureSensitive = path.StartsWith("/dev/", StringComparison.CurrentCulture);
        var ordinal          = path.StartsWith("/dev/", StringComparison.Ordinal);

        Assert.False(ordinal);
        Skip.IfNot(cultureSensitive, "this ICU version does not ignore the character; nothing to observe.");

        Assert.False(IsBlockDevice(path));            // Ordinal
        Assert.False(IsReservedPath(path));
        Assert.Equal(ValidationFlags.None, Validate(path, ValidationFlags.None).Identified);
    }

    /// <summary>[Pin] The control: a clean /dev path agrees under both comparers.</summary>
    [SkippableTheory]
    [InlineData("/dev/sda")]
    [InlineData("/dev/null")]
    public void Dev_Prefix_Agrees_Under_Both_Comparers_Without_Ignorable_Chars(string path)
    {
        Skip.IfNot(OperatingSystem.IsLinux());

        Assert.StartsWith("/dev/", path, StringComparison.Ordinal);
        Assert.StartsWith("/dev/", path, StringComparison.CurrentCulture);
        
        Assert.True(IsBlockDevice(path));
        Assert.True(IsReservedPath(path));
    }

    /// <summary>[Guard] A trailing separator must not make the kernel follow the link.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void GetUnixFileType_Does_Not_Follow_A_Link_With_A_Trailing_Separator()
    {
        using var scratch = new ScratchSpace();
        var dir = Path.Combine(scratch.RootDirectory, "dir");
        var target = Directory.CreateDirectory(dir).FullName;
        var link = Path.Combine(scratch.RootDirectory, "link");
        LiveTests.CreateSymlink_Or_SkipCall(link, target, isDirectory: true);

        Assert.Equal(UnixFileType.Symlink, GetUnixFileType(link));
        Assert.Equal(UnixFileType.Symlink, GetUnixFileType(link + "/"));
    }

    // ---------------------------------------------------------------- L-09

    /// <summary>
    /// [Pin] L-09: two hardlinks to one inode both produce a usable handle, because the
    /// post-open check compares dev/ino and not st_nlink.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    [SupportedOSPlatform("freebsd")]
    [UnsupportedOSPlatform("windows")]
    public void ValidatePathHandle_Accepts_Two_HardLinks_To_The_Same_Inode()
    {
        using var scratch = new ScratchSpace();
        var first = scratch.CreateFile("hl-a.txt");
        var second = Path.Combine(scratch.RootDirectory, "hl-b.txt");

        try
        {
            CreateHardLinkUnix(first!, second);
        }
        catch (IOException)
        {
            Skip.If(true, "the filesystem refused link(2).");
        }

        using var ra = ValidatePathHandle(first!, ValidationFlags.IsFile);
        using var rb = ValidatePathHandle(second, ValidationFlags.IsFile);

        Assert.True(ra.Validation.IsValid, ra.Validation.FailureReason);
        Assert.True(rb.Validation.IsValid, rb.Validation.FailureReason);
        Assert.NotNull(ra.Handle);
        Assert.NotNull(rb.Handle);

        Assert.Equal(0, FStatManaged(ra.Handle!, out var sa));
        Assert.Equal(0, FStatManaged(rb.Handle!, out var sb));
        Assert.Equal(sa.st_ino, sb.st_ino);
        Assert.Equal(sa.st_dev, sb.st_dev);
    }
}
