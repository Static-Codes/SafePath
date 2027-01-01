using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;
using static SafePath.NativeError;

namespace SafePath.Tests.Shared;

/// <summary>
/// ValidatePathHandle never throws because a path could not be opened: it returns a null handle and a reason. <br/>
/// Callers may depend on those reasons, so each one is pinned here word for word.
/// </summary>
public sealed class FailureReasonTests
{
    /// <summary> The wording is part of the contract. Update this table only when changing it on purpose. </summary>
    [Theory]
    [InlineData("the path does not exist", FailureReasons.DoesNotExist)]
    [InlineData("the path no longer exists", FailureReasons.NoLongerExists)]
    [InlineData("access was denied", FailureReasons.AccessDenied)]
    [InlineData("the path had changed to a symlink, which was refused at open", FailureReasons.SymlinkRefused)]
    [InlineData("a parent of the path is no longer a directory, or is now a symlink", FailureReasons.ParentNotDirectory)]
    [InlineData("the path, or one of its segments, is too long for the file system", FailureReasons.NameTooLong)]
    [InlineData("too many files are open", FailureReasons.TooManyOpenFiles)]
    [InlineData("the file system is read-only", FailureReasons.ReadOnlyFileSystem)]
    [InlineData("the file is in use by another process", FailureReasons.InUse)]
    [InlineData("the path had changed since it was validated", FailureReasons.ChangedSinceValidated)]
    [InlineData("the path had changed between validation and opening; The handle was safely disposed", FailureReasons.ChangedAtOpen)]
    [InlineData("the path had changed between validation and opening; it is now a link or cannot be opened", FailureReasons.BecameLink)]
    [InlineData("the volume provides no file ID, so the file cannot be verified", FailureReasons.NoFileId)]
    [InlineData("the validation result holds no identity to compare against", FailureReasons.NoIdentity)]
    [InlineData("Failed to resolve the provided path to an absolute path on the disk.", FailureReasons.Unresolvable)]
    public void Wording_Is_Pinned(string expected, string actual) => Assert.Equal(expected, actual);

    [SkippableTheory]
    [InlineData(ENOENT, FailureReasons.NoLongerExists)]
    [InlineData(ENOTDIR, FailureReasons.ParentNotDirectory)]
    [InlineData(EACCES, FailureReasons.AccessDenied)]
    [InlineData(EPERM, FailureReasons.AccessDenied)]
    [InlineData(EMFILE, FailureReasons.TooManyOpenFiles)]
    [InlineData(ENFILE, FailureReasons.TooManyOpenFiles)]
    [InlineData(EROFS, FailureReasons.ReadOnlyFileSystem)]
    [InlineData(ETXTBSY, FailureReasons.InUse)]
    [InlineData(5, "openat failed with errno 5")]
    public void Errno_Maps_To_A_Reason(int errno, string expected)
    {
        Skip.If(OperatingSystem.IsWindows(), "errno is not used on Windows.");
        Assert.Equal(expected, FailureReasons.FromErrno(errno));
    }

    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    public void Errno_That_Differs_Between_Hosts_Maps_To_A_Reason()
    {
        Assert.Equal(FailureReasons.SymlinkRefused, FailureReasons.FromErrno(ELOOP));
        Assert.Equal(FailureReasons.NameTooLong, FailureReasons.FromErrno(NativeError.ENAMETOOLONG));
        if (OperatingSystem.IsFreeBSD()) { Assert.Equal(FailureReasons.SymlinkRefused, FailureReasons.FromErrno(31)); }
    }

    /// <summary> The codes are plain numbers, so this runs on every host. </summary>
    [Theory]
    [InlineData(2, FailureReasons.NoLongerExists)]
    [InlineData(3, FailureReasons.NoLongerExists)]
    [InlineData(4, FailureReasons.TooManyOpenFiles)]
    [InlineData(5, FailureReasons.AccessDenied)]
    [InlineData(19, FailureReasons.ReadOnlyFileSystem)]
    [InlineData(32, FailureReasons.InUse)]
    [InlineData(206, FailureReasons.NameTooLong)]
    [InlineData(1920, FailureReasons.BecameLink)]
    [InlineData(87, "CreateFileW failed with Windows error 87")]
    public void Windows_Error_Maps_To_A_Reason(int error, string expected) => Assert.Equal(expected, FailureReasons.FromWindowsError(error));

    [SkippableTheory]
    [InlineData(ENOENT, typeof(FileNotFoundException))]
    [InlineData(ENOTDIR, typeof(DirectoryNotFoundException))]
    [InlineData(EACCES, typeof(UnauthorizedAccessException))]
    [InlineData(EPERM, typeof(UnauthorizedAccessException))]
    [InlineData(NativeError.StatUnavailable, typeof(PlatformNotSupportedException))]
    [InlineData(5, typeof(IOException))]
    public void Errno_Maps_To_A_Bcl_Exception(int errno, Type expected)
    {
        Skip.If(OperatingSystem.IsWindows(), "errno is not used on Windows.");
        Assert.Equal(expected, NativeError.ToException(errno, "/x").GetType());
    }

    /// <summary> The end-to-end form: each refusal comes back as a closed result, and never as an exception. </summary>
    [PlatformFact(TestPlatform.Linux | TestPlatform.MacOS | TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void A_Failed_Open_Returns_A_Closed_Result()
    {
        using var scratch = new ScratchSpace();

        AssertRefused("deleted.txt", File.Delete, FailureReasons.NoLongerExists);
        AssertRefused("linked.txt", p => { File.Move(p, p + ".moved"); File.CreateSymbolicLink(p, p + ".moved"); }, FailureReasons.SymlinkRefused);

        if (!Environment.IsPrivilegedProcess) {
            AssertRefused("denied.txt", p => File.SetUnixFileMode(p, UnixFileMode.None), FailureReasons.AccessDenied);
        }

        void AssertRefused(string name, Action<string> beforeOpen, string expected)
        {
            using var result = ValidatePathHandleCore(scratch.CreateFile(name)!, ValidationFlags.IsFile, beforeOpen: beforeOpen);

            Assert.Null(result.Handle);
            Assert.False(result.Validation.IsValid);
            Assert.Equal(expected, result.Validation.FailureReason);
        }
    }
}
