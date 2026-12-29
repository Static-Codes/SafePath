using SafePath.Tests.Shared;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using Xunit;
using Xunit.Sdk;
using static SafePath.Library;
using static SafePath.Tests.Windows.Win32DriveUtilities;

namespace SafePath.Tests.Windows;

/// <summary>
/// Audit H-02: FileIdInfo.Identifier is `new(High, Low)` and nothing else.
/// VolumeSerialNumber is never read, GetPathIdentity assigns the same value to Dev and
/// Ino, and SafeFileHandleMatchesFullPath compares only Dev. Two files on different
/// volumes with the same FileId therefore compare equal.
///
/// Prerequisite for the last two tests: WindowsHandleInfo must expose VolumeSerialNumber
/// (add it to the record and populate it in TryGetHandleInfoWindows).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsIdentityTestsGetFileInformationByHandleExNativeWindows
{
    /// <summary>[Guard] Dev and Ino must be distinct fields, not the same 128-bit value twice.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void PathIdentity_Splits_Volume_Serial_And_FileId()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("identity.txt");

        Identify(file, file, out var identity);

        Assert.NotNull(identity.FullPath);
        Assert.True(identity.Exists);
        Assert.NotEqual(UInt128.Zero, identity.Ino);
        Assert.NotEqual(identity.Dev, identity.Ino);
    }

    /// <summary>[Guard] Dev must equal the FILE_ID_INFO volume serial, per the docs at ValidateHandle.cs:155 and :413.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void PathIdentity_Dev_Is_The_Volume_Serial_Number()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("volume.txt");
        using var handle = File.OpenHandle(file!);

        var expected = VolumeSerialOf(handle);
        Identify(file, file, out var identity);

        Assert.Equal(expected, (ulong)identity.Dev);
    }

    /// <summary>
    /// [Guard] The Windows counterpart to the Unix test
    /// SafeFileHandleMatchesFullPath_Rejects_Mismatching_Device_Id.
    /// </summary>
    [Theory]
    [InlineData("Dev")]
    [InlineData("Ino")]
    [InlineData("Both")]
    public void SafeFileHandleMatchesFullPath_Rejects_A_Tampered_Identity(string which)
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("tamper.txt");
        using var handle = File.OpenHandle(file!);

        Identify(file, file, out var identity);
        Assert.True(SafeFileHandleMatchesFullPath(handle, file!, identity));

        var tampered = which switch
        {
            "Dev"  => identity with { Dev  = identity.Dev  + 1 },
            "Ino"  => identity with { Ino  = identity.Ino  + 1 },
            _      => identity with { Dev  = identity.Dev  + 1, Ino = identity.Ino + 1 },
        };

        Assert.False(SafeFileHandleMatchesFullPath(handle, file!, tampered), which);
    }

    /// <summary>[Guard] A zero identity must fail closed (already true; kept as a regression guard).</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void SafeFileHandleMatchesFullPath_Rejects_A_Default_Identity()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("zero.txt");
        using var handle = File.OpenHandle(file!);

        Identify(file, file, out var identity);
        Assert.False(SafeFileHandleMatchesFullPath(handle, file!, default));
        Assert.False(SafeFileHandleMatchesFullPath(handle, file!, identity with { Dev = 0, Ino = 0 }));
    }

    /// <summary>
    /// [Pin] The exact scenario H-02 describes, minus a second volume: a subst drive and
    /// its source resolve to the SAME volume, so the file ids agree. When a second volume
    /// is added to the matrix this becomes a [Guard] with `Assert.False`.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void Same_FileId_Across_A_Subst_Drive_Currently_Matches()
    {
        using var scratch = new ScratchSpace();
        var dir  = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "targetDir")).FullName;
        var file = Path.Combine(dir, "shared.txt");
        File.WriteAllText(file, "x");

        string? drive = null;
        try
        {
            drive = CreateVirtualDrive(dir);
            var viaSubst = Path.Combine(drive, "shared.txt");

            Identify(file, file, out var direct);
            Identify(viaSubst, viaSubst, out var substituted);

            // Identical FileId => H-02 is only caught by the final-path check, not by Dev/Ino.
            Assert.Equal(direct.Ino, substituted.Ino);

            using var handle = File.OpenHandle(file);
            Assert.False(SafeFileHandleMatchesFullPath(handle, viaSubst, substituted));
        }
        finally { if (drive is not null) { RemoveNetworkOrVirtualDrive(drive, isVirtual: true); } }
    }

    /// <summary>
    /// [Guard] A volume that supplies no FILE_ID_INFO (FAT/exFAT, some network shares) must
    /// produce a distinct "volume provides no file id" reason rather than the misleading
    /// "the path had changed between validation and opening" at ValidateHandle.cs:446.
    /// Skips when the host has no such volume.
    /// </summary>
    [SkippableFact]
    [SupportedOSPlatform("windows")]
    public void A_Volume_Without_FileId_Reports_A_Distinct_Reason()
    {
        var candidate = DriveInfo.GetDrives()
            .FirstOrDefault(d => d.IsReady && d.DriveFormat is "FAT32" or "exFAT");

        Skip.If(candidate is null, "no FAT32/exFAT volume is attached to this host.");

        var dir  = Path.Combine(candidate!.RootDirectory.FullName.TrimEnd('\\'), "safepath");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "noid.txt");
        File.WriteAllText(file, "x");

        using var result = ValidatePathHandle(file, ValidationFlags.IsFile);

        Assert.Null(result.Handle);
        Assert.DoesNotContain("path had changed", result.Validation.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Attempts to resolve the <see cref="FileIdInfo.VolumeSerialNumber"/> from the provided <paramref name="handle"/>.
    /// </summary>
    /// <param name="handle">A <see cref="SafeFileHandle"/> whose volume serial number is to be resolved.</param>
    /// <returns>The <see cref="FileIdInfo.VolumeSerialNumber"/> from the provided <paramref name="handle"/>.</returns>
    /// <exception cref="TrueException"/>
    internal static unsafe ulong VolumeSerialOf(SafeFileHandle handle)
    {
        var success = GetFileInformationByHandleExNativeWindows(handle, FileIdInfoClass, out FileIdInfo info, (uint)sizeof(FileIdInfo));
        Assert.True(success);
        return info.VolumeSerialNumber;
    }
}
