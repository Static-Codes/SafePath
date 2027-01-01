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

using static SafePath.NativeError;

namespace SafePath;

#pragma warning disable CS1574 // XML comment has cref attribute that could not be resolved
/// <summary>
/// A collection of constant error messages given by <see cref="Library.ValidatePathHandle(string, Library.ValidationFlags, FileAccess, bool)"/> for a path refusal.
/// </summary>
/// <remarks>
/// These will be assigned to <see cref="Library.PathValidationResult.FailureReason"/>. <br/> <br/>
/// 
/// Maintainers Notes: <br/>
/// <list type="bullet">
/// <item>Any changes to these constants will change the behavior of multiple tests. <br/> </item>
/// <item>If a constant is changed, its associated test assertions must be changed to match. <br/> </item>
/// <item><see cref="SafePath.Tests.Shared.FailureReasonTests"/> will fail if a mismatch is present. </item>
/// </list>
/// </remarks>
#pragma warning restore CS1574 // XML comment has cref attribute that could not be resolved
internal static class FailureReasons
{
    internal const string Unresolvable = "Failed to resolve the provided path to an absolute path on the disk.";
    internal const string DoesNotExist = "the path does not exist";
    internal const string NoLongerExists = "the path no longer exists";
    internal const string AccessDenied = "access was denied";
    internal const string SymlinkRefused = "the path had changed to a symlink, which was refused at open";
    internal const string ParentNotDirectory = "a parent of the path is no longer a directory, or is now a symlink";
    internal const string NameTooLong = "the path, or one of its segments, is too long for the file system";
    internal const string TooManyOpenFiles = "too many files are open";
    internal const string ReadOnlyFileSystem = "the file system is read-only";
    internal const string InUse = "the file is in use by another process";
    internal const string ChangedSinceValidated = "the path had changed since it was validated";
    internal const string ChangedAtOpen = "the path had changed between validation and opening; The handle was safely disposed";
    internal const string BecameLink = "the path had changed between validation and opening; it is now a link or cannot be opened";
    internal const string NoFileId = "the volume provides no file ID, so the file cannot be verified";
    internal const string NoIdentity = "the validation result holds no identity to compare against";

    /// <summary> 
    /// Resolves the <see cref="FailureReasons"/> constant associated with the <paramref name="errno"/> from a failed <c>openat(2)</c> or <c>openat2(2)</c> call. 
    /// </summary>
    internal static string FromErrno(int errno) => errno switch
    {
        EMFILE or ENFILE => TooManyOpenFiles,
        ENOENT => NoLongerExists,
        EPERM or EACCES => AccessDenied,
        ENOTDIR => ParentNotDirectory,
        EROFS => ReadOnlyFileSystem,
        ETXTBSY => InUse,
        _ when IsRefusedSymlink(errno) => SymlinkRefused,
        _ when errno == ENAMETOOLONG => NameTooLong,
        _ => $"openat failed with errno {errno}"
    };

    /// <summary> 
    /// Resolves the <see cref="FailureReasons"/> constant associated with the <paramref name="error"/> from a failed <c>CreateFileW</c> call. 
    /// </summary>
    internal static string FromWindowsError(int error) => error switch
    {
        (int)ERROR_FILE_NOT_FOUND or (int)ERROR_PATH_NOT_FOUND => NoLongerExists,
        ERROR_ACCESS_DENIED => AccessDenied,
        ERROR_SHARING_VIOLATION => InUse,
        ERROR_TOO_MANY_OPEN_FILES => TooManyOpenFiles,
        ERROR_WRITE_PROTECT => ReadOnlyFileSystem,
        ERROR_FILENAME_EXCED_RANGE => NameTooLong,
        ERROR_CANT_ACCESS_FILE => BecameLink,
        _ => $"CreateFileW failed with Windows error {error}"
    };
}
