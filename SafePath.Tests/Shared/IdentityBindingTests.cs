using Xunit;
using static SafePath.Library;

namespace SafePath.Tests.Shared;

/// <summary>
/// A handle must belong to the very file that was classified, both inside ValidatePathHandle and across the
/// <c>Validate</c> then <c>ValidatePathHandle</c> sequence.
/// </summary>
public sealed class IdentityBindingTests
{
    /// <summary>
    /// Deletes and recreates the file, so that the file system can give the new file the same inode number. <br/>
    /// Every other swap test moves the original aside, which prevents exactly that.
    /// </summary>
    [PlatformFact(TestPlatform.All)]
    public void A_File_Recreated_At_Open_Is_Refused()
    {
        using var scratch = new ScratchSpace();

        for (int i = 0; i < 50; i++)
        {
            var file = scratch.CreateFile($"recreated-{i}.txt", "original")!;

            // Outside Linux the creation time is what tells the files apart, so it needs to differ.
            if (!OperatingSystem.IsLinux()) { Thread.Sleep(20); }

            using var result = ValidatePathHandleCore(file, ValidationFlags.IsFile, beforeOpen: path =>
            {
                File.Delete(path);
                File.WriteAllText(path, "replacement");
            });

            Assert.Null(result.Handle);
            Assert.Equal(FailureReasons.ChangedAtOpen, result.Validation.FailureReason);
        }
    }

    [PlatformFact(TestPlatform.All)]
    public void A_Validated_File_Can_Be_Opened()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt", "content")!;

        var validated = Validate(file, ValidationFlags.IsFile);
        using var opened = ValidatePathHandle(validated, FileAccess.ReadWrite);

        Assert.True(opened.Validation.IsValid, opened.Validation.FailureReason);
        Assert.Equal(validated, opened.Validation);

        RandomAccess.Write(opened.Handle!, "CONTENT"u8, 0);
        var buffer = new byte[7];
        Assert.Equal(7, RandomAccess.Read(opened.Handle!, buffer, 0));
        Assert.Equal("CONTENT", System.Text.Encoding.UTF8.GetString(buffer));
    }

    [PlatformFact(TestPlatform.All)]
    public void A_File_Replaced_After_Validate_Is_Refused()
    {
        using var scratch = new ScratchSpace();
        var moved = scratch.CreateFile("moved.txt")!;
        var recreated = scratch.CreateFile("recreated.txt")!;

        // See the remarks on ValidatePathHandle: files created within the same few milliseconds may not be told apart.
        Thread.Sleep(50);

        var movedResult = Validate(moved, ValidationFlags.IsFile);
        var recreatedResult = Validate(recreated, ValidationFlags.IsFile);

        // Reading the identity directly shows whether this file system records enough to detect the second case.
        var canDetectRecreation = OperatingSystem.IsWindows() || (LStatManaged(recreated, out var st) == 0 && st.st_birthtime != 0);

        File.Move(moved, moved + ".old");
        File.WriteAllText(moved, "replacement");
        File.Delete(recreated);
        File.WriteAllText(recreated, "replacement");

        AssertRefused(movedResult);
        if (canDetectRecreation) { AssertRefused(recreatedResult); }

        static void AssertRefused(PathValidationResult validated)
        {
            using var opened = ValidatePathHandle(validated);
            Assert.Null(opened.Handle);
            Assert.Equal(FailureReasons.ChangedSinceValidated, opened.Validation.FailureReason);
        }
    }

    [PlatformFact(TestPlatform.All)]
    public void A_Failed_Validation_Is_Passed_Through_Unopened()
    {
        using var scratch = new ScratchSpace();
        var validated = Validate(scratch.CreateFile("file.txt")!, ValidationFlags.IsDirectory);

        using var opened = ValidatePathHandle(validated);

        Assert.Null(opened.Handle);
        Assert.Same(validated, opened.Validation);
    }

    /// <summary> A record can be built or edited by hand, which must not be a way around validation. </summary>
    [PlatformFact(TestPlatform.All)]
    public void A_Handmade_Result_Is_Refused()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt")!;
        var other = scratch.CreateFile("other.txt")!;

        var handmade = new PathValidationResult(true, ValidationFlags.None, ValidationFlags.IsFile, file, null);
        var redirected = Validate(file, ValidationFlags.IsFile) with { FullPath = other };

        foreach (var result in new[] { handmade, redirected })
        {
            using var opened = ValidatePathHandle(result);
            Assert.Null(opened.Handle);
            Assert.Equal(FailureReasons.NoIdentity, opened.Validation.FailureReason);
        }
    }

    [PlatformFact(TestPlatform.All)]
    public void Invalid_Access_Is_Rejected_Whether_Or_Not_The_File_Exists()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("file.txt")!;

        Assert.Throws<ArgumentOutOfRangeException>(() => ValidatePathHandle(file, ValidationFlags.None, (FileAccess)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ValidatePathHandle(file + ".missing", ValidationFlags.None, (FileAccess)0));
        Assert.Throws<ArgumentNullException>(() => ValidatePathHandle((PathValidationResult)null!));
    }

    /// <summary> One thread keeps replacing the file while others open it; every handle must read the content its identity belongs to. </summary>
    [PlatformFact(TestPlatform.Linux)]
    public void A_File_Replaced_Continuously_Is_Never_Opened_As_The_Original()
    {
        using var scratch = new ScratchSpace();
        var file = scratch.CreateFile("busy.txt", "original")!;
        Thread.Sleep(50);

        var validated = Validate(file, ValidationFlags.IsFile);
        using var stop = new CancellationTokenSource();

        File.Delete(file);
        File.WriteAllText(file, "replacement");

        var swapper = Task.Run(() => {
            while (!stop.IsCancellationRequested) { File.Delete(file); File.WriteAllText(file, "replacement"); }
        });

        try
        {
            Parallel.For(0, 2000, _ => {
                using var opened = ValidatePathHandle(validated);
                Assert.Null(opened.Handle);
            });
        }
        finally { stop.Cancel(); swapper.Wait(); }
    }
}
