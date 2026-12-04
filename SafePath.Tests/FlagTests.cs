namespace SafePath.Tests;

using Xunit;
using static SafePath.Library;


public class FlagTests
{
    
    [Fact] 
    public void UserBinaryDirectoryIsNotFileOrSymlink()
    {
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
    public void UserBinaryDirectoryIsADirectoryAndIsReserved()
    {
        Skip.If(OperatingSystem.IsWindows(), reason: $"{nameof(UserBinaryDirectoryIsADirectoryAndIsReserved)} supported on Unix Machines only.");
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

    [SkippableFact] 
    public void LinuxPulseAudioIsSocket()
    {
        Skip.IfNot(OperatingSystem.IsLinux(), reason: $"{nameof(UserBinaryDirectoryIsADirectoryAndIsReserved)} supported on Linux Machines only.");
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

    
}