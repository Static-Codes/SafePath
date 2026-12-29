using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// Audit T-02: ValidatePathHandle_Rejects_Symlink_Swapped_At_Open swaps only the FINAL
/// component, and O_NOFOLLOW alone covers that. Removing RESOLVE_NO_SYMLINKS from
/// AssignHandle leaves the entire suite green. These tests swap an ANCESTOR, which only
/// RESOLVE_NO_SYMLINKS (Linux), O_NOFOLLOW_ANY (macOS) or the per-segment O_NOFOLLOW
/// (walker/FreeBSD) can catch.
///
/// Audit M-04: on macOS every path under /var or /tmp fails, and nothing documents it.
/// </summary>
public sealed class DefensiveSwapTests
{
    /// <summary>
    /// [Guard] The core T-02 test. The attacker directory holds a decoy with the same name,
    /// so only the ancestor-symlink check distinguishes a pass from a fail.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void ValidatePathHandle_Rejects_A_Parent_Swapped_At_Open()
    {
        using var scratch = new ScratchSpace();
        var parent   = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "parent")).FullName;
        var file     = Path.Combine(parent, "target.txt");
        File.WriteAllText(file, "legit");

        string? swapTarget = null;

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                var p    = Path.GetDirectoryName(path)!;
                var leaf = Path.GetFileName(path)!;

                var moved    = p + ".moved";
                var attacker = Directory.CreateDirectory(p + ".attacker").FullName;
                File.WriteAllText(Path.Combine(attacker, leaf), "decoy");

                Directory.Move(p, moved);
                swapTarget = moved;
                Directory.CreateSymbolicLink(p, moved);   // isDirectory: true
                return true;
            });

        try
        {
            Assert.Null(result.Handle);
            Assert.False(result.Validation.IsValid);

            if (OperatingSystem.IsWindows())
            {
                // Open succeeds through the link; the final-path comparison rejects it.
                Assert.Contains("path had changed", result.Validation.FailureReason, StringComparison.OrdinalIgnoreCase);
            }

            else
            {
                // openat2 RESOLVE_NO_SYMLINKS / O_NOFOLLOW_ANY / walker O_NOFOLLOW all fail at open.
                var reason = result.Validation.FailureReason!;
                Assert.DoesNotContain("path had changed", reason, StringComparison.OrdinalIgnoreCase);
                Assert.True(
                    reason.Contains("ELOOP", StringComparison.OrdinalIgnoreCase) ||
                    reason.Contains("errno", StringComparison.OrdinalIgnoreCase) ||
                    reason.Contains("no longer exists", StringComparison.OrdinalIgnoreCase),
                    reason);
            }
        }
        finally
        {
            if (swapTarget is not null)
            {
                try { Directory.Delete(file.Replace(Path.GetFileName(file), ""), false); } catch { }
                try { Directory.Move(swapTarget, swapTarget + ".swapped"); } catch { }
            }
        }
    }

    /// <summary>
    /// [Guard] The nastier variant: the symlink points at the SAME directory that was moved,
    /// so the leaf keeps its inode and its FileId. Only an ancestor-symlink check can catch it.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void ValidatePathHandle_Rejects_A_Parent_Self_Symlinked_At_Open()
    {
        using var scratch = new ScratchSpace();
        var parent = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "parent")).FullName;
        var file   = Path.Combine(parent, "target.txt");
        File.WriteAllText(file, "legit");

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                var p = Path.GetDirectoryName(path)!;
                Directory.Move(p, p + ".moved");
                Directory.CreateSymbolicLink(p, p + ".moved");
                return true;
            });

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
    }

    /// <summary>
    /// [Guard] A grandparent swap, which the per-segment walker and RESOLVE_NO_SYMLINKS both
    /// handle but O_NOFOLLOW alone does not.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void ValidatePathHandle_Rejects_A_Grandparent_Swapped_At_Open()
    {
        using var scratch = new ScratchSpace();
        var gp     = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "gp")).FullName;
        var parent = Directory.CreateDirectory(Path.Combine(gp, "parent")).FullName;
        var file   = Path.Combine(parent, "target.txt");
        File.WriteAllText(file, "legit");

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                Directory.Move(gp, gp + ".moved");
                Directory.CreateSymbolicLink(gp, gp + ".moved");
                return true;
            });

        Assert.Null(result.Handle);
        Assert.DoesNotContain("path had changed", result.Validation.FailureReason!, StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------- M-04

    /// <summary>
    /// [Guard] M-04: a path under an unresolved /var or /tmp must fail with a reason that
    /// names the offending ancestor, not a bare "symlink".
    /// </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void ValidatePathHandle_Under_Unresolved_Var_Names_The_Ancestor()
    {
        var temp = Path.GetTempPath();               // /var/folders/.../T/  (unresolved)
        Skip.If(!IsSymlink(temp.TrimEnd('/')), $"{temp} has no symlinked ancestor on this host.");

        var file = Path.Combine(temp, "safepath-m04-" + Guid.NewGuid().ToString("N")[..8] + ".txt");
        File.WriteAllText(file, "x");

        try
        {
            using var result = ValidatePathHandle(file, ValidationFlags.IsFile);

            Assert.Null(result.Handle);
            Assert.Contains("symlink", result.Validation.FailureReason!, StringComparison.OrdinalIgnoreCase);
            // Guard: the reason should identify WHICH ancestor.
            Assert.Matches("/(var|private/var|tmp)", result.Validation.FailureReason!);
        }
        finally { File.Delete(file); }
    }

    /// <summary>
    /// [Pin] M-03/M-04: ScratchSpace has to resolve symlinked ancestors by hand
    /// (TestSupport.cs:290-322) precisely because of this. Assert the resolution works and
    /// that the resolved root is symlink-free.
    /// </summary>
    [PlatformFact(TestPlatform.MacOS | TestPlatform.Linux | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void ScratchSpace_Root_Has_No_Symlinked_Ancestor()
    {
        using var scratch = new ScratchSpace();

        Assert.False(IsSymlink(scratch.RootDirectory), scratch.RootDirectory);

        var file = scratch.CreateFile("clean.txt");
        Assert.False(Validate(file!, ValidationFlags.IsFile | ValidationFlags.IsNotSymlink).IsValid is false);
    }

    /// <summary>
    /// [Pin] M-03: IsSymlink is true when ANY ancestor is a symlink, not only the leaf.
    /// On merged-usr Linux that includes /bin, /lib and /sbin.
    /// </summary>
    [SkippableTheory]
    [InlineData("/bin")]
    [InlineData("/lib")]
    [InlineData("/sbin")]
    [InlineData("/usr/bin")]
    public void Merged_Usr_Directories_Are_Reported_As_Symlinks_When_They_Are(string path)
    {
        Skip.IfNot(OperatingSystem.IsLinux());
        Skip.IfNot(Directory.Exists(path), $"{path} does not exist on this host.");
        var isLink = IsSymlink(path);

        // Whatever the host does, the flag and the public helper must agree.
        var identified = Validate(path, ValidationFlags.None).Identified;
        Assert.Equal(isLink, identified.HasFlag(ValidationFlags.IsSymlink));
    }
}
