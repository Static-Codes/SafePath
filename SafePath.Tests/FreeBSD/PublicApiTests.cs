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


namespace SafePath.Tests.FreeBSD;

/// <summary> These tests cover the public API surface of SafePath for FreeBSD 12+ on both x64 and ARM64. </summary>
public sealed class PublicApiTests
{

    /// <summary> FreeBSD ships a <c>/rescue</c> directory that needs to be classified as a reserved system path. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void RescueDirectory_Is_ReservedDirectory()
    {
        var result = Validate("/rescue", ValidationFlags.IsDirectory | ValidationFlags.IsReserved);
        Assert.True(result.IsValid, result.FailureReason);
    }

    /// <summary> <see cref="CurrentLayout"> must resolve to <see cref="macOSLayout"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void IsFreeBSDLayout() => Assert.Equal(FreeBsdLayout, CurrentLayout);

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/>  </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void ScratchSpaceFilesAreProperlyClassified_FreeBSD() => LiveTests.ScratchSpace_Files_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void ScratchSpace_Is_UserWritable_FreeBSD() => LiveTests.ScratchSpace_Is_UserWritable();

    /// <summary> See comments on <see cref="LiveTests.Symlinks_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void Symlinks_Are_ProperlyClassified_FreeBSD() => LiveTests.Symlinks_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.DevNull_Is_A_CharacterDevice"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    [UnsupportedOSPlatform("windows")]
    public void DevNull_Is_A_CharacterDevice_FreeBSD() => LiveTests.DevNull_Is_A_CharacterDevice();

    /// <summary> See comments on <see cref="LiveTests.NamedPipe_Is_ProperlyClassified"/>.  </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    [SupportedOSPlatform("freebsd")]
    public void NamedPipe_Is_ProperlyClassified_FreeBSD() => LiveTests.NamedPipe_Is_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.NonExistentPath_Is_StillValid"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void NonExistentPath_Is_StillValid_FreeBSD() => LiveTests.NonExistentPath_Is_StillValid();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Returns_Usable_Handle"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Returns_UsableHandle_FreeBSD() => LiveTests.ValidatePathHandle_Returns_Usable_Handle();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Refuses_A_Symlink"/>  </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void ValidatePathHandle_Refuses_A_Symlink_FreeBSD() => LiveTests.ValidatePathHandle_Refuses_A_Symlink();

    /// <summary> See comments on <see cref="LiveTests.UserBinaryDirectory_Is_ReservedDirectory_Unix"/>. </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void UserBinaryDirectory_Is_ReservedDirectory_FreeBSD() => LiveTests.UserBinaryDirectory_Is_ReservedDirectory_Unix();

    /// <summary> See comments on <see cref="LiveTests.ReservedPaths_Are_CaseSensitive_Unix"/>.</summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    public void ReservedPaths_Are_CaseSensitive_FreeBSD() => LiveTests.ReservedPaths_Are_CaseSensitive_Unix();

    /// <summary> See comments on <see cref="LiveTests.LStatInode_Matches_StatInode_Unix"/>  </summary>
    [PlatformFact(TestPlatform.FreeBSD)]
    [SupportedOSPlatform("freebsd")]
    public void LStatInode_Matches_StatInode_FreeBSD() => LiveTests.LStatInode_Matches_StatInode_Unix();
}
