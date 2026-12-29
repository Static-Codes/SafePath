using SafePath.Tests.Shared;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests;

/// <summary>
/// Audit T-03: the only Windows ValidatePathHandle tests are usable-handle, symlink refusal,
/// short name, directory and mapped/subst drives. Nothing exercises the post-open
/// verification on Windows at all.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsToctouTests
{
    /// <summary>
    /// [Guard] The Windows counterpart of the Unix
    /// ValidatePathHandle_Rejects_RegularFile_Swapped_After_Open.
    /// OpenForAccessWindows opens the replacement; the FileId differs.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Rejects_A_File_Replaced_Between_Validate_And_Open()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("target.txt", "original");

        using var result = ValidatePathHandle(file!, ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                File.Move(path, path + ".moved");
                File.WriteAllText(path, "replacement");
                return true;
            });

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("path had changed", result.Validation.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// [Guard] Hardlink swap. NTFS FileId is per file object, so a hardlink to
    /// other.txt at target.txt carries other.txt's id and must mismatch.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public unsafe void ValidatePathHandle_Rejects_A_HardLink_Swapped_Between_Validate_And_Open()
    {
        using var scratch = new ScratchSpace();
        var original = scratch.CreateFile("target.txt", "original");
        var other    = scratch.CreateFile("other.txt",  "attacker");

        using var result = ValidatePathHandle(original!, ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                File.Move(path, path + ".moved");
                Assert.True(CreateHardLinkW(path, other!, null));
                return true;
            });

        Assert.Null(result.Handle);
        Assert.Contains("path had changed", result.Validation.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private unsafe static partial bool CreateHardLinkW(string lpFileName, string lpExistingFileName, void* lpSecurityAttributes);

    /// <summary>
    /// [Guard] T-03 + the Windows half of T-02: an ancestor is replaced by a junction.
    /// FILE_FLAG_OPEN_REPARSE_POINT only affects the final component, so the open succeeds
    /// and SafeFileHandleMatchesFullPath's final-path comparison is what rejects it.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void ValidatePathHandle_Rejects_A_Parent_Replaced_With_A_Junction()
    {
        using var scratch = new ScratchSpace();
        var parent   = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "parent")).FullName;
        var attacker = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "attacker")).FullName;
        var file = Path.Combine(parent, "target.txt");
        File.WriteAllText(file, "legit");
        File.WriteAllText(Path.Combine(attacker, "target.txt"), "decoy");

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile,
            beforeOpen: path =>
            {
                var p = Path.GetDirectoryName(path)!;
                Directory.Move(p, p + ".moved");

                var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{p}\" \"{attacker}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                using var proc = System.Diagnostics.Process.Start(psi)!;
                proc.WaitForExit();
                Assert.Equal(0, proc.ExitCode);
                return true;
            });

        Assert.Null(result.Handle);
        Assert.False(result.Validation.IsValid);
        Assert.Contains("path had changed", result.Validation.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// [Guard] H-02 end-to-end: after the Dev/Ino split, tampering with either half of the
    /// identity must be caught by the post-open comparison, not only by the final-path check.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void SafeFileHandleMatchesFullPath_Catches_Both_Halves_Of_The_Identity()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("split.txt");
        using var handle = File.OpenHandle(file!);

        Identify(file, file, out var identity);

        Assert.True(SafeFileHandleMatchesFullPath(handle, file!, identity));
        Assert.False(SafeFileHandleMatchesFullPath(handle, file!, identity with { Dev = identity.Dev + 1 }));
        Assert.False(SafeFileHandleMatchesFullPath(handle, file!, identity with { Ino = identity.Ino + 1 }));
    }

    /// <summary>
    /// [Pin] The cloud / dedup reopen branch in OpenForAccessWindows (Library.Windows.cs:470-555).
    /// Requires a synced provider; skips otherwise.
    /// </summary>
    [SkippableFact]
    [SupportedOSPlatform("windows")]
    public void OpenForAccessWindows_Reopens_A_Cloud_Placeholder()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        };

        string? candidate = null;
        try
        {
            candidate = Directory.EnumerateFiles(root, "*.docx", options)
                .Take(200)
                .FirstOrDefault(f =>
                {
                    try { return File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
                });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Skip.If(true, $"cloud placeholder discovery was blocked: {ex.Message}");
        }

        Skip.If(candidate is null, "no cloud reparse point was found under the user profile.");

        var error = OpenForAccessWindows(candidate, FileAccess.Read, out var handle);

        Assert.Equal(0, error);
        using (handle) { Assert.NotNull(handle); }
    }
}
