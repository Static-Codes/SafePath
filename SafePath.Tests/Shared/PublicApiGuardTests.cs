using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// Audit M-08: the standalone helpers validate their input differently from Validate.
/// IsSymlink skips the length and NUL checks; GetUnixFileType/IsPipe/IsSocket/IsBlockDevice
/// use a raw Path.GetFullPath and throw arbitrary BCL exceptions.
///
/// Audit M-07: IsReservedPath returned false ("not reserved") when TryGetFullPath failed.
/// </summary>
public sealed class PublicApiGuardTests
{
    public static TheoryData<string> RejectedInputs
    {
        get
        {
            var data = new TheoryData<string>
            {
                null!,                                                // null/whitespace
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

    /// <summary>[Guard] IsReservedPath rejects the same input as every other helper.</summary>
    [Theory]
    [MemberData(nameof(RejectedInputs))]
    public static void IsReservedPath_Rejects_Bad_Input(string path) => AssertGuarded(() => IsReservedPath(path), path);

    /// <summary>[Guard] PATH_MAX counts bytes on Unix, so a path of two-byte characters is too long at half as many.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void MultiByte_Path_Length_Is_Measured_In_Bytes()
    {
        var segment = new string('é', 100);
        var path = "/" + string.Join('/', Enumerable.Repeat(segment, (int)PathLength.Max / 200 + 1));

        Assert.True(path.Length < PathLength.Max);
        Assert.Throws<PathTooLongException>(() => Validate(path, ValidationFlags.None));
        Assert.Throws<PathTooLongException>(() => IsSymlink(path));
    }

    /// <summary>[Guard] Every public helper throws the BCL exception for the failure, instead of a bare IOException.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void Helpers_Throw_The_Matching_Bcl_Exception()
    {
        using var scratch = new ScratchSpace();
        var longName = Path.Combine(scratch.RootDirectory, new string('a', 300));

        Assert.Throws<PathTooLongException>(() => IsSymlink(longName));
        Assert.Throws<PathTooLongException>(() => GetUnixFileType(longName));

        var locked = Directory.CreateDirectory(Path.Combine(scratch.RootDirectory, "locked"), UnixFileMode.None).FullName;

        try
        {
            Skip.If(Environment.IsPrivilegedProcess, "root ignores mode bits.");

            var child = Path.Combine(locked, "child.txt");
            Assert.Throws<UnauthorizedAccessException>(() => IsSymlink(child));
            Assert.Throws<UnauthorizedAccessException>(() => GetUnixFileType(child));
            Assert.Throws<UnauthorizedAccessException>(() => IsPipe(child));
            Assert.Throws<UnauthorizedAccessException>(() => IsSocket(child));
            Assert.Throws<UnauthorizedAccessException>(() => IsBlockDevice(child));
        }
        finally { File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }

    /// <summary>[Guard] A reserved path is recognized by its text, even if the user is not allowed to search it.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.FreeBSD)]
    public void Reserved_Path_Below_An_Unsearchable_Directory_Is_Reserved() => Assert.True(IsReservedPath("/root/.ssh/id_rsa"));

    /// <summary>[Guard] The root itself is reserved, without making everything below it reserved.</summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void The_Root_Is_Reserved_By_Exact_Match()
    {
        Assert.True(IsReservedPath("/"));
        Assert.False(IsReservedPath("/opt/anything"));
    }

    /// <summary>
    /// [Guard] A namespaced path with an odd ending must be reserved or throw -- never return false.
    ///
    /// The device namespace check answers this one. The case where resolution itself fails needs a deleted
    /// working directory, which is shared by the whole process, so it has to be tested from a child process.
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
