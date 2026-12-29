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

namespace SafePath.Tests.Linux;

/// <summary> 
/// These tests cover as much of mainstream Linux as possible while not making me lose my absolute sanity. <br/>
/// This includes glibc and musl coverage on both x64 and ARM64, along with checking that <see cref="CurrentLayout"/> matches <see cref="LinuxLayout"/>.
/// </summary>
public sealed class PublicApiTests
{
    /// <summary> <see cref="CurrentLayout"> must resolve to <see cref="LinuxLayout"/>, which uses statx(2) not lstat(2). </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void IsLinuxLayout() => Assert.Equal(LinuxLayout, CurrentLayout);
    
    /// <summary> PATH_MAX is 4096 on both glibc and musl. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void PathMaxIs4096() => Assert.Equal(4096, PathLength.Max);

    /// <summary> Reservation matching is based off whole path segments, not string prefixes. <br/>
    /// This test guards against regression in the <see cref="ValidationFlags"/> <b>IsReserved</b>/<b>IsNotReserved</b></summary>
    [PlatformFact(TestPlatform.Linux)]
    public void PathReservation_Matching_Uses_WholePath_Segments_Linux()
    {
        Assert.True(IsReservedPath("/etc"));
        Assert.True(IsReservedPath("/etc/"));
        Assert.True(IsReservedPath("/etc/ssh/sshd_config"));
        Assert.True(IsReservedPath("/tmp/../etc/passwd"));

        Assert.False(IsReservedPath("/etcetera"));
        Assert.False(IsReservedPath("/home/bin/Desktop"));
        Assert.False(IsReservedPath("/home/user/etc"));
    }

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Files_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void ScratchSpaceFiles_Are_ProperlyClassified() => LiveTests.ScratchSpace_Files_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.ScratchSpace_Is_UserWritable"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void ScratchSpace_Is_UserWritable() => LiveTests.ScratchSpace_Is_UserWritable();

    /// <summary> See comments on <see cref="LiveTests.Symlinks_Are_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void Symlinks_Are_ProperlyClassified() => LiveTests.Symlinks_Are_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.DevNull_Is_A_CharacterDevice"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    [UnsupportedOSPlatform("windows")]
    public void DevNull_Is_A_CharacterDevice() => LiveTests.DevNull_Is_A_CharacterDevice();

    /// <summary> See comments on <see cref="LiveTests.NamedPipe_Is_ProperlyClassified"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    [SupportedOSPlatform("linux")]
    public void NamedPipe_Is_ProperlyClassified_Linux() => LiveTests.NamedPipe_Is_ProperlyClassified();

    /// <summary> See comments on <see cref="LiveTests.NonExistentPath_Is_StillValid"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void NonExistentPath_IsStillValid_Linux() => LiveTests.NonExistentPath_Is_StillValid();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Returns_Usable_Handle"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void ValidatePathHandle_Returns_UsableHandle_Linux() => LiveTests.ValidatePathHandle_Returns_Usable_Handle();

    /// <summary> See comments on <see cref="LiveTests.ValidatePathHandle_Refuses_A_Symlink"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void ValidatePathHandle_Refuses_A_Symlink_Linux() => LiveTests.ValidatePathHandle_Refuses_A_Symlink();

    /// <summary> See comments on <see cref="LiveTests.LStatInode_Matches_StatInode_Unix"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    [SupportedOSPlatform("linux")]
    public void StatxInode_Matches_StatInode_Linux() => LiveTests.LStatInode_Matches_StatInode_Unix();

    /// <summary> See comments on <see cref="LiveTests.UserBinaryDirectory_Is_ReservedDirectory_Unix"/>. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void UserBinaryDirectory_IsReservedDirectory_Linux() => LiveTests.UserBinaryDirectory_Is_ReservedDirectory_Unix();

    /// <summary> See comments on <see cref="LiveTests.ReservedPaths_Are_CaseSensitive_Unix"/>.</summary>
    [PlatformFact(TestPlatform.Linux)]
    public void ReservedPaths_Are_CaseSensitive_Linux() => LiveTests.ReservedPaths_Are_CaseSensitive_Unix();

    
}
