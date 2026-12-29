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

using System.Reflection;
using System.Text;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// <see cref="PathTooLongException"/> includes the NUL terminator added through UTF-8/UTF-16 marshalling. <br/>
/// These tests ensure the max accepted path is <see cref="PathLength.Max"/> - 1. 
/// </summary>
public class PathLengthTests
{
    /// <summary> Ensuring a path with a length of <c>PathLength.Max</c> is rejected. </summary>
    [PlatformFact(TestPlatform.All)]
    public static void Path_At_PathLength_Max_Is_Rejected()
    {
        var path = BuildPath((int)PathLength.Max);

        PathValidationResult? result = default;

        Exception? ex = default;

        try {
            result = Validate(path, ValidationFlags.None);
        }

        catch (Exception exc) {
            ex = exc;
        }

        Assert.True(
            condition: ex is PathTooLongException, 
            userMessage: "A regression in PathLength.Max or Library.Validate has occurred."
        );

        Assert.Null(result?.IsValid);
    }

    
    /// <summary> Ensuring a path with a length of <c>PathLength.Max - 1</c> is accepted. </summary>
    [PlatformFact(TestPlatform.All)]
    public static void PathOneUnderMaxLength_IsAccepted()
    {
        var path = BuildPath((int)PathLength.Max - 1);

        PathValidationResult? result = default;

        Exception? ex = default;

        try {
            result = Validate(path, ValidationFlags.None);
        }

        catch (Exception exc) {
            ex = exc;
        }

        Assert.Null(ex);
        Assert.True(
            condition: result?.IsValid,
            userMessage: "A regression in PathLength.Max or Library.Validate has occurred."
        );
    }


    /// <summary> Ensuring a path with a length of <c>PathLength.Max + 1</c> is rejected. </summary>
    [PlatformFact(TestPlatform.All)]
    public static void PathOneOverMaxLength_IsRejected()
    {
        var path = BuildPath((int)PathLength.Max + 1);

        PathValidationResult? result = default;

        Exception? ex = default;

        try {
            result = Validate(path, ValidationFlags.None);
        }

        catch (Exception exc) {
            ex = exc;
        }

        Assert.True(
            condition: ex is PathTooLongException,    
            userMessage: "A regression in PathLength.Max or Library.Validate has occurred."
        );
        Assert.Null(result?.IsValid);
    }

    /// <summary> Ensuring an empty path is rejected. </summary>
    [PlatformFact(TestPlatform.All)]
    public static void EmptyPath_IsRejected() => 
        Assert.Throws<ArgumentException>(() => Validate(string.Empty, ValidationFlags.None));
    

    [PlatformFact(TestPlatform.All)]
    public static void PathConfError_IsCaughtAndMarshalled()
    {
        Skip.If(IsMusl, "musl's pathconf implementation ignores the path argument, and returns a constant 4096.");

        var method = typeof(PathLength).GetMethod(
            "GetMaxPathLength",
            BindingFlags.Static | BindingFlags.NonPublic
        );

        Assert.NotNull(method);

        if (OperatingSystem.IsWindows())
        {
            var value = Assert.IsType<long>(method!.Invoke(null, ["."]));

            Assert.Equal(260, value);
            return;
        }

        var ex = Assert.Throws<TargetInvocationException>(() => method!.Invoke(null, [""]));

        var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("pathconf", inner.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(
            inner.Message.Contains("Error code:", StringComparison.Ordinal) ||
            inner.Message.Contains("no error", StringComparison.OrdinalIgnoreCase),
            inner.Message
        );
    }

    internal static string BuildPath(int totalLength)
    {
        var isWindows = OperatingSystem.IsWindows();
        var root = isWindows ? "C:\\" : "/";
        var separator = isWindows ? '\\' : '/';

        if (totalLength <= root.Length) {
            return root[..Math.Max(0, totalLength)];
        }

        var sb = new StringBuilder(totalLength);
        sb.Append(root);
        var segment = 0;

        while (sb.Length < totalLength)
        {
            // Avoiding an ENAMETOOLONG by adhering to a length under the documented NAME_MAX of 250 on macOS/Linux/FreeBSD.
            // As for windows, there doesn't appear to be a path segment max, and the MAX_PATH on windows is 260 which is well above 200 aswell.
            if (segment == 200) {
                sb.Append(separator);
                segment = 0;
            }
            else {
                sb.Append('a');
                segment++;
            }
        }

        return sb.ToString(0, totalLength);
    }
}