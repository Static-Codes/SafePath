using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// Audit M-08: the standalone helpers validate their input differently from Validate.
/// IsSymlink skips the length and NUL checks; GetUnixFileType/IsPipe/IsSocket/IsBlockDevice
/// use a raw Path.GetFullPath and throw arbitrary BCL exceptions.
///
/// Audit M-07: IsReservedPath returns false ("not reserved") when TryGetFullPath fails.
/// </summary>
public sealed class PublicApiGuardTests
{
    public static TheoryData<string> RejectedInputs
    {
        get
        {
            var data = new TheoryData<string>
            {
                "",                                                   // null/whitespace
                " ",                                                  // null/whitespace
                "\t\r\n",                                             // null/whitespace
                new('a', (int)PathLength.Max),                        // PathTooLongException
                "/tmp/safepath\0/../../etc/passwd",                   // NUL
            };
            return data;
        }
    }

    private static void AssertGuarded(Action act, string path)
    {
        var ex = Record.Exception(act);

        Assert.NotNull(ex);
        Assert.True(
            ex is ArgumentException or PathTooLongException,
            $"{path} produced {ex!.GetType().Name}: {ex.Message}");
    }

    /// <summary>[Guard] Validate is the reference implementation; these are the others.</summary>
    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void Validate_Rejects_Bad_Input(string path) => AssertGuarded(() => Validate(path, ValidationFlags.None), path);

    /// <summary>[Guard] M-08: IsSymlink passes `null!` into GetPathIdentity when resolution fails.</summary>
    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void IsSymlink_Rejects_Bad_Input_With_ArgumentException(string path) => AssertGuarded(() => IsSymlink(path), path);

    /// <summary>
    /// [Guard] M-08: an over-long path must be rejected as PathTooLongException
    /// (matching Validate), not surfaced as an lstat EFAULT IOException.
    /// </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void IsSymlink_OverLong_Path_Throws_PathTooLongException()
    {
        var path = new string('a', (int)PathLength.Max);
        var ex = Record.Exception(() => IsSymlink(path));

        Assert.NotNull(ex);
        Assert.IsType<PathTooLongException>(ex);
    }

    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void GetUnixFileType_Rejects_Bad_Input(string path) => AssertGuarded(() => GetUnixFileType(path), path);

    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void IsPipe_Rejects_Bad_Input(string path) => AssertGuarded(() => IsPipe(path), path);

    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void IsSocket_Rejects_Bad_Input(string path) => AssertGuarded(() => IsSocket(path), path);

    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void IsBlockDevice_Rejects_Bad_Input(string path) => AssertGuarded(() => IsBlockDevice(path), path);

    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void ValidatePathHandle_Rejects_Bad_Input(string path) 
        => AssertGuarded(() => ValidatePathHandle(path, ValidationFlags.None), path);

    /// <summary>[Pin] IsReservedPath accepts a null rawPath when fullPath is supplied.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void IsReservedPath_Accepts_A_Null_RawPath_When_FullPath_Is_Supplied_Unix()
    {
        Assert.True(IsReservedPath("/usr/bin"));
        Assert.True(IsReservedPath(null, "/usr/bin"));
    }

    /// <summary>[Pin] IsReservedPath accepts a null rawPath when fullPath is supplied.</summary>
    [PlatformFact(TestPlatform.Windows)]
    public void IsReservedPath_Accepts_A_Null_RawPath_When_FullPath_Is_Supplied_Windows()
    {
        var path = $@"{Path.GetPathRoot(Environment.SystemDirectory)}Windows\System32";
        Assert.True(IsReservedPath(path));
        Assert.True(IsReservedPath(null, path));
    }

    /// <summary>
    /// [Guard] M-07: when TryGetFullPath fails and no fullPath was supplied, IsReservedPath
    /// must fail CLOSED (return true) or throw -- never return false.
    ///
    /// NOTE: a deterministic trigger needs a seam, because Path.GetFullPath is pure managed
    /// on .NET and rarely throws for a length/NUL-checked string. The cheapest seam is an
    /// internal overload taking a resolver delegate:
    ///   internal static bool IsReservedPath(string? rawPath, Func<string,string?> resolver, ...)
    /// Until then this is the Windows-only observable case.
    /// </summary>
    [PlatformFact(TestPlatform.Windows)]
    public void IsReservedPath_Fails_Closed_When_Resolution_Fails()
    {
        // A \\?\ path with a trailing dot/space survives Path.GetFullPath but not Win32.
        var unresolvable = @"\\?\C:\safepath\dir... \";

        var ex = Record.Exception(() => IsReservedPath(unresolvable));

        if (ex is null) {
            Assert.True(IsReservedPath(unresolvable), "must fail closed, not open");
        }

        else {
            Assert.IsType<ArgumentException>(ex);
        }
    }
}
