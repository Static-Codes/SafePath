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

namespace SafePath.Tests;

using System.Runtime.Versioning;
using Xunit;
using static SafePath.Library;


public class FlagTests
{
    
    [SkippableFact]
    [UnsupportedOSPlatform("windows")] 
    public void UserBinaryDirectoryIsNotFileOrSymlink_Unix()
    {
        Skip.If(
            OperatingSystem.IsWindows(), 
            reason: $"{nameof(UserBinaryDirectoryIsNotFileOrSymlink_Unix)} supported on Unix Machines only."
        );
        

        var path = "/usr/bin";
        var flags = ValidationFlags.IsNotFile | ValidationFlags.IsNotSymlink;
        var result = Validate(path, flags);
        try {
            Assert.True(result.IsValid);
        }
        catch (Xunit.Sdk.TrueException ex) {
            Console.WriteLine($"Failed to validate {path} using flags {flags}.");
            Console.WriteLine($"Failure reason: {result.FailureReason}");
            Console.WriteLine($"Error: {ex.Message}");
            Environment.Exit(1);
        }
    }

    [SkippableFact] 
    [UnsupportedOSPlatform("windows")]
    public void UserBinaryDirectory_IsADirectoryAndIsReserved_Unix()
    {
        Skip.If(
            OperatingSystem.IsWindows(), 
            reason: $"{nameof(UserBinaryDirectory_IsADirectoryAndIsReserved_Unix)} supported on Unix Machines only."
        );
        
        var path = "/usr/bin";
        var flags = ValidationFlags.IsDirectory | ValidationFlags.IsReserved;
        var result = Validate(path, flags);
        try {
            Assert.True(result.IsValid);
        }
        catch (Xunit.Sdk.TrueException ex) {
            Console.WriteLine($"Failed to validate {path} using flags {flags}.");
            Console.WriteLine($"Failure reason: {result.FailureReason}");
            Console.WriteLine($"Error: {ex.Message}");
            Environment.Exit(1);
        }
    }

    [PlatformFact(TestPlatform.Linux)]
    public void PulseAudioIsSocketAndIsReserved_Linux()
    {
        var path = "/run/user/1000/pulse/native";
        var flags = ValidationFlags.IsSocket | ValidationFlags.IsReserved;
        var result = Validate(path, flags);
        try {
            Assert.True(result.IsValid);
        }
        catch (Xunit.Sdk.TrueException ex) {
            Console.WriteLine($"Failed to validate {path} using flags {flags}.");
            Console.WriteLine($"Failure reason: {result.FailureReason}");
            Console.WriteLine($"Error: {ex.Message}");
            Environment.Exit(1);
        }
    }


    [PlatformFact(TestPlatform.MacOS)]
    public void PulseAudioIsNotSocketMacOS()
    {
        Skip.IfNot(OperatingSystem.IsMacOS(), reason: $"{nameof(PulseAudioIsNotSocketMacOS)} supported on Linux Machines only.");
        var path = "/usr/bin";
        var flags = ValidationFlags.IsNotSocket;
        var result = Validate(path, flags);
        try {
            Assert.True(result.IsValid);
        }
        catch (Xunit.Sdk.TrueException ex) {
            Console.WriteLine($"Failed to validate {path} using flags {flags}.");
            Console.WriteLine($"Failure reason: {result.FailureReason}");
            Console.WriteLine($"Error: {ex.Message}");
            Environment.Exit(1);
        }
    }

    
}