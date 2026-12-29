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

using SafePath.Tests.Shared;
using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.macOS;

/// <summary> These tests cover macOS 12+ both x64 and ARM64. </summary>
public sealed class PublicApiTests
{
    /// <summary> /tmp is a link to /private/tmp on macOS, so it is reported as a symlink. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void Tmp_Is_A_Symlink_MacOS() => Assert.True(IsSymlink("/tmp"));

    /// <summary> <see cref="CurrentLayout"> must resolve to <see cref="macOSLayout"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void IsMacOSLayout() => Assert.Equal(macOSLayout, CurrentLayout);

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/>  </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void ScratchSpaceFiles_Are_ProperlyClassified_MacOS() => LiveTests.ScratchSpace_Files_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void ScratchSpace_Is_UserWritable_MacOS() => LiveTests.ScratchSpace_Is_UserWritable();

    /// <summary> See comments on <see cref="LiveTests.Symlinks_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void SymlinksAreProperlyClassified_MacOS() => LiveTests.Symlinks_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.DevNull_Is_A_CharacterDevice"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    [UnsupportedOSPlatform("windows")]
    public void DevNullIsACharacterDevice_MacOS() => LiveTests.DevNull_Is_A_CharacterDevice();

    /// <summary> See comments on <see cref="LiveTests.NamedPipe_Is_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    [SupportedOSPlatform("osx")]
    public void NamedPipeIsProperlyClassified_MacOS() => LiveTests.NamedPipe_Is_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.NonExistentPath_Is_StillValid"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void MissingPathIsValidInput_MacOS() => LiveTests.NonExistentPath_Is_StillValid();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Returns_Usable_Handle"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void ValidatePathHandleReturnsAUsableHandle_MacOS() => LiveTests.ValidatePathHandle_Returns_Usable_Handle();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Refuses_A_Symlink"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void ValidatePathHandleRefusesASymlink_MacOS() => LiveTests.ValidatePathHandle_Refuses_A_Symlink();

    /// <summary> See comments on <see cref="LiveTests.UserBinaryDirectory_Is_ReservedDirectory_Unix"/>. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void UserBinaryDirectory_IsReservedDirectory_MacOS() => LiveTests.UserBinaryDirectory_Is_ReservedDirectory_Unix();

    /// <summary> macOS paths are not case sensitive, this test ensures that remains true in all future releases. </summary>
    [PlatformFact(TestPlatform.MacOS)]
    public void ReservedPaths_Are_CaseInsensitive_MacOS()
    {
        string[] reserved = [
            "/etc/hosts", "/ETC/hosts", "/private/ETC/hosts", "/PRIVATE/etc/hosts",
            "/LIBRARY/Preferences", "/applications",
        ];

        foreach (var path in reserved) {
            Assert.True(IsReservedPath(path), path);
        }

        using var result = ValidatePathHandle("/private/ETC/hosts", ValidationFlags.IsNotReserved);

        Assert.Null(result.Handle);
        Assert.Contains("reserved", result.Validation.FailureReason);
    }

    /// <summary> See comments on <see cref="LiveTests.LStatInode_Matches_StatInode_Unix"/>.</summary>
    [PlatformFact(TestPlatform.MacOS)]
    [SupportedOSPlatform("osx")]
    public void LstatInode_Matches_StatInode_MacOS() => LiveTests.LStatInode_Matches_StatInode_Unix();
}
