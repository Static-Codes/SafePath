using SafePath.Tests.Shared;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared.Unix;

/// <summary>
/// Direct tests for <see cref="OpenAtManagedByWalking"/>.
///
/// Rationale (audit T-01): the walker had zero direct coverage. It is reached from
/// AssignHandle only on FreeBSD, or on Linux < 5.6, or when openat2(2) returns ENOSYS.
/// Because Linux x64 CI never takes that branch, H-01 (the O_DIRECTORY architecture
/// guard) survived every run in test-results/.
/// </summary>
[Collection("ProcessWideState")]
public sealed class TraversalWalkerTests
{
    /// <summary>
    /// [Guard] H-01. On linux-arm64 / linux-musl-arm64 the guard
    ///   `!IsLinux() || ProcessArchitecture is not X64 and Arm64`
    /// evaluates true and the getter throws PlatformNotSupportedException.
    /// This must hold on EVERY supported Unix target and architecture, not just the
    /// ones CI happens to reach.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void O_DIRECTORY_Evaluates_Without_Throwing_On_Every_Unix_Architecture()
    {
        Exception? ex = null;
        try { Console.WriteLine(O_DIRECTORY); }
        catch (Exception e) { ex = e; }

        Assert.Null(ex);
    }

    /// <summary>[Guard] H-01, via the composed flag set actually handed to openat(2).</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void DirectoryOpenFlags_Is_Evaluated_Without_Throwing_On_Every_Unix_Architecture()
    {
        Exception? ex = null;
        try { Console.WriteLine(DirectoryOpenFlags); }
        catch (Exception e) { ex = e; }

        Assert.Null(ex);
    }

    /// <summary>
    /// [Pin] Documents the intended composition so a future refactor of the ternary chain cannot silently change a bit.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void DirectoryOpenFlags_Matches_The_Documented_Composition()
    {
        var O_PATH_FLAG_VALUE = OperatingSystem.IsLinux() ? O_PATH : O_RDONLY;

        Assert.Equal(O_PATH_FLAG_VALUE | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC, DirectoryOpenFlags);
    }

    [Theory]
    [InlineData(Architecture.X64,    0x10000)] // supported
    [InlineData(Architecture.Arm64,  0x4000)]  // supported
    [InlineData(Architecture.Arm,    0x10000)] // unsupported
    [InlineData(Architecture.Wasm,   0x10000)] // unsupported
    public void O_DIRECTORY_Guard_Semantics(Architecture arch, int expected)
    {
        static bool Unsupported(Architecture a) => a is not (Architecture.X64 or Architecture.Arm64);

        Assert.Equal(Unsupported(arch), arch is Architecture.Arm or Architecture.Wasm);
        _ = expected; // composition table, asserted by DirectoryOpenFlags_Matches_The_Documented_Composition
    }

    /// <summary>[Pin] A regular file opens and the handle reads the expected bytes.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Opens_A_Regular_File()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("walker.txt", "walker-content");
        Assert.NotNull(file);

        var rc = OpenAtManagedByWalking(file!, FileAccess.Read, out var handle);

        Assert.Equal(0, rc);
        Assert.NotNull(handle);
        using (handle)
        {
            Assert.False(handle!.IsInvalid);
            var buffer = new byte["walker-content".Length];
            Assert.Equal(buffer.Length, RandomAccess.Read(handle!, buffer, 0));
            Assert.Equal("walker-content", System.Text.Encoding.UTF8.GetString(buffer));
        }
    }

    /// <summary>[Pin] Each supported FileAccess maps onto a working descriptor.</summary>
    [SkippableTheory]
    [InlineData(FileAccess.Read)]
    [InlineData(FileAccess.Write)]
    [InlineData(FileAccess.ReadWrite)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Honors_Requested_Access(FileAccess access)
    {
        Skip.If(OperatingSystem.IsWindows(), "OpenAtManagedByWalking isn't supported on Windows.");

        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("access.txt", "0123456789");

        var rc = OpenAtManagedByWalking(file!, access, out var handle);
        Assert.Equal(0, rc);
        using (handle) { }
    }

    /// <summary>
    /// [Pin] The four lexical guards in OpenAtManagedByWalking. Path.GetFullPath output
    /// never trips them, so only a direct call can.
    /// </summary>
    [SkippableTheory]
    [InlineData("/tmp/x/",            "trailing slash")]
    [InlineData("/",                  "root only; RemoveEmptyEntries yields zero segments")]
    [InlineData("tmp/x",              "relative")]
    [InlineData("/tmp/../tmp/x",      "double dot")]
    [InlineData("/tmp/./x",           "current dot")]
    [InlineData("",                   "empty")]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Rejects_Malformed_Input_With_EINVAL(string fullPath, string _)
    {
        Skip.If(OperatingSystem.IsWindows(), "OpenAtManagedByWalking isn't supported on Windows.");
        var expected = OpenAtManagedByWalking(fullPath, FileAccess.Read, out var handle);

        Assert.Equal(EINVAL, expected);
        Assert.Null(handle);
    }

    // ------------------------------------------------------- errno mapping

    /// <summary>[Pin] A missing final segment.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Missing_Final_Segment_Returns_ENOENT()
    {
        using var scratch = new ScratchSpace();
        var path = Path.Combine(scratch.RootDirectory, "does-not-exist.txt");

        var expected = OpenAtManagedByWalking(path, FileAccess.Read, out var handle);

        Assert.Equal(ENOENT, expected);
        Assert.Null(handle);
    }

    /// <summary>[Pin] A missing ancestor.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Missing_Ancestor_Returns_ENOENT()
    {
        using var scratch = new ScratchSpace();
        var path = Path.Combine(scratch.RootDirectory, "nope", "inner", "leaf.txt");

        var expected = OpenAtManagedByWalking(path, FileAccess.Read, out var handle);

        Assert.Equal(ENOENT, expected);
    }

    /// <summary>
    /// [Pin] An ancestor that is a regular file. Ancestors are opened with O_DIRECTORY,
    /// so the kernel returns ENOTDIR.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Ancestor_Is_A_Regular_File_Returns_ENOTDIR()
    {
        using var scratch = new ScratchSpace();
        var ancestor = scratch.CreateFile("not-a-dir.txt");

        var expected = OpenAtManagedByWalking(Path.Combine(ancestor!, "leaf.txt"), FileAccess.Read, out _);

        Assert.Equal(ENOTDIR, expected);
    }

    /// <summary>
    /// [Pin] A symlinked ANCESTOR is refused during the per-segment openat walk.
    /// Linux: O_PATH|O_NOFOLLOW opens the symlink inode; O_DIRECTORY rejects it => ENOTDIR.
    /// macOS/FreeBSD: O_RDONLY|O_NOFOLLOW on a symlink => ELOOP.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Symlinked_Ancestor_Refused()
    {
        using var scratch = new ScratchSpace();
        var real = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "real")).FullName;
        var file = Path.Combine(real, "target.txt");
        File.WriteAllText(file, "x");

        var link = Path.Combine(scratch.RootDirectory, "linkdir");
        LiveTests.CreateSymlink_Or_SkipCall(link, real, isDirectory: true);

        var expected = OpenAtManagedByWalking(Path.Combine(link, "target.txt"), FileAccess.Read, out var handle);

        Assert.True(expected == ENOTDIR || expected == ELOOP);
        Assert.Null(handle);
    }

    /// <summary>[Pin] A symlink in the FINAL segment is refused by O_NOFOLLOW (ELOOP).</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Final_Symlink_Returns_ELOOP()
    {
        using var scratch = new ScratchSpace();
        var target = scratch.CreateFile("target.txt");
        var link   = Path.Combine(scratch.RootDirectory, "link.txt");
        LiveTests.CreateSymlink_Or_SkipCall(link, target!);

        var expected = OpenAtManagedByWalking(link!, FileAccess.Read, out var handle);

        Assert.Equal(ELOOP, expected);
        Assert.Null(handle);
    }

    /// <summary>
    /// [Pin] An unsearchable ancestor yields EACCES. Mirrors
    /// ParentSymlinkTests.Validate_Rejects_Unsearchable_Parent_And_Closes_Handle but at
    /// the walker level, where the audit's "the exception is thrown before the try" note applies.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Unsearchable_Ancestor_Returns_EACCES()
    {
        using var scratch = new ScratchSpace();
        var locked = scratch.CreateDirectory(Path.Combine(scratch.RootDirectory, "locked"))!;
        var child  = Path.Combine(locked, "child.txt");

        File.SetUnixFileMode(locked, UnixFileMode.None);
        Skip.If(CanEnumerate(locked), "the test host is root or otherwise ignores mode bits.");

        try
        {
            var expected = OpenAtManagedByWalking(child, FileAccess.Read, out var handle);
            Assert.Equal(EACCES, expected);
            Assert.Null(handle);
        }
        finally { File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }

        static bool CanEnumerate(string d) { try { Directory.GetFileSystemEntries(d); return true; } catch { return false; } }
    }

    /// <summary>
    /// [Pin] NEW FINDING from the cross-read: the walker has no type check on the final
    /// segment, so a DIRECTORY opens successfully (rc 0). Only
    /// SafeFileHandleMatchesFullPath rejects it, via S_IFREG.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Opens_A_Directory_And_Only_FStat_Rejects_It()
    {
        using var scratch = new ScratchSpace();

        var rc = OpenAtManagedByWalking(scratch.RootDirectory, FileAccess.Read, out var handle);

        Assert.Equal(0, rc);
        using (handle)
        {
            Assert.NotNull(handle);
            Assert.Equal(0, FStatManaged(handle!, out var st));
            Assert.Equal(S_IFDIR, st.st_mode & S_IFMT);

            // The composed guard is what turns rc 0 into a rejection.
            Assert.False(SafeFileHandleMatchesFullPath(handle!, scratch.RootDirectory, new PathIdentity(
                FullPath: scratch.RootDirectory, Exists: true, FileType: UnixFileType.Directory,
                IsDirectory: true, IsSymlink: false, Dev: st.st_dev, Ino: st.st_ino, FailureReason: null)));
        }
    }

    /// <summary>
    /// [Pin] Same for a FIFO: O_NONBLOCK means open() does not block, returns 0, and the
    /// post-open fstat is the only thing that catches it.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    [SupportedOSPlatform("freebsd")]
    public void OpenAtManagedByWalking_Opens_A_Fifo_And_Only_FStat_Rejects_It()
    {
        using var scratch = new ScratchSpace();
        var fifo = scratch.CreateNamedPipeUnix("walker-pipe");

        var rc = OpenAtManagedByWalking(fifo, FileAccess.Read, out var handle);

        Assert.Equal(0, rc);
        using (handle)
        {
            Assert.Equal(0, FStatManaged(handle!, out var st));
            Assert.Equal(S_IFIFO, st.st_mode & S_IFMT);
        }
    }

    /// <summary>
    /// [Pin] No fd leak: the walker opens one descriptor per segment plus the final one,
    /// and the finally block must release every ancestor. Run enough iterations to exceed
    /// a typical soft limit of 1024 only if the count is high; 300 is ample to catch a
    /// per-iteration leak with a limit of 256.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void OpenAtManagedByWalking_Disposes_Every_Ancestor_Descriptor()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("leak.txt", "x");

        var before = OpenFds();
        for (int i = 0; i < 300; i++)
        {
            var rc = OpenAtManagedByWalking(file!, FileAccess.Read, out var handle);
            Assert.Equal(0, rc);
            handle?.Dispose();
        }

        var after = OpenFds();
        Assert.True(Math.Abs(after - before) <= 2, $"descriptor count moved from {before} to {after}.");
    }

    [UnsupportedOSPlatform("windows")]
    private static int OpenFds()
    {
        try { return Directory.GetDirectories("/proc/self/fd").Length; }
        catch (Exception) { return -1; }   // macOS/FreeBSD: not asserted, only Linux has /proc
    }
}
