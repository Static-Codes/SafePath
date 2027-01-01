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

namespace SafePath;

using System.Runtime.InteropServices;

/// <summary>
/// A managed wrapper around the Unix/Linux <c>pathconf</c> function in <c>(g)libc/musl</c>. <br/>
/// Windows is also supported, however, a constant limit of 260 (MAX_PATH) is enforced, with device namespace prefixes being rejected.
/// </summary>
/// <remarks> 
/// <b>Windows</b> <c>MAX_PATH</c> Reference: https://learn.microsoft.com/en-us/windows/win32/fileio/maximum-file-path-limitation?tabs=registry
/// </remarks>
public static partial class PathLength
{
    /// <summary> A managed wrapper around the Unix PathConf function from <c>(g)libc/musl</c>. </summary>
    /// <param name="path">The path to use for determination. </param>
    /// <param name="name">An <c>Int32</c> representing a variable code defined by the version of <c>(g)libc/musl</c> in use. </param>
    /// <remarks> <c>StringMarshalling.Utf8</c> appends a NUL TERM, therefore this call is runtime safe. </remarks>
    /// <returns></returns>
    [LibraryImport("libc", EntryPoint = "pathconf", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial long PathConf(string path, int name);

    /// <summary>_PC_PATH_MAX (PATH_MAX) </summary>
    /// <remarks>https://github.com/bminor/glibc/tree/master/sysdeps/posix/pathconf.c#L38 </remarks>
    private const int _PC_PATH_MAX_LINUX = 4;

    /// <summary>_PC_PATH_MAX (PATH_MAX) </summary>
    /// <remarks>https://github.com/apple-oss-distributions/xnu/blob/main/bsd/sys/unistd.h#L146 </remarks>
    private const int _PC_PATH_MAX_UNIX = 5;


    /// <remarks>https://learn.microsoft.com/en-us/windows/win32/fileio/maximum-file-path-limitation?tabs=registry</remarks>
    private const int PATH_MAX = 260;

    /// <summary>
    /// Queries the current host platform and returns the appropriate path length. <br/>
    /// If the current host platform is not supported, a <see cref="PlatformNotSupportedException"/> is thrown.
    /// </summary>
    /// <param name="path">The path to use for determination</param>
    /// <returns>A <see cref="long"/> representing the max path length for the current host. </returns>
    /// <exception cref="PlatformNotSupportedException"/>
    private static long GetMaxPathLength(string? path = null)
    {
        // If no path is provided for lookup, the Unix root directory is used.
        // The root directory will always exist, and will always be searchable.
        // This eliminates any potential for access errors stemming from using the current working directory.
        path ??= "/";

        long result;

        if (OperatingSystem.IsWindows()) { return PATH_MAX; }

        else if (OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD()) {
            result = PathConf(path, _PC_PATH_MAX_UNIX);
        }

        else if (OperatingSystem.IsLinux()) {
            result = PathConf(path, _PC_PATH_MAX_LINUX);
        }

        else 
        {
            throw new PlatformNotSupportedException(
                string.Join(Environment.NewLine, [
                    $"PathLength.{nameof(GetMaxPathLength)} only supports: Windows, macOS, FreeBSD, and Linux.",
                    $"Your current platform is: {RuntimeInformation.OSDescription}"
                ]));
        }

        if (result == -1) {
            
            var errno = Marshal.GetLastPInvokeError();

            if (errno != 0) {
                throw new InvalidOperationException(
                    string.Join(Environment.NewLine, [
                        "pathconf failed to determine the current host's max path length.",
                        $"Error code: {errno}",
                        $"Message: {Marshal.GetLastPInvokeErrorMessage()}"]
                    )
                );
            }

            throw new InvalidOperationException(
                string.Join(' ', [
                    "pathconf returned a -1 status code, but no error;",
                    "therefore it is possible that your current host does not have a defined path length limit."
                ])
            );
        }

        return result;
    }

    /// <summary> The maximum supported path length for the current host operating system. </summary>
    public static readonly long Max = GetMaxPathLength();
}