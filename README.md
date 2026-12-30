SafePath is a lightweight library for path classification and validation in .NET 10.

Coming in at only 64 kilobytes when compiled, it's small but powerful!

## Supported Platforms
| Platform                                                | Architecture(s) |
| ------------------------------------------------------- | --------------- |
| Windows 10/11                                           | x64 Only        |
| macOS 12+                                               | x64 + ARM64     |
| FreeBSD 12+                                             | x64 + ARM64     |
| Linux 4.11+ (**glibc 2.28**+ or **musl 1.2.5**+)        | x64 + ARM64     |
| WSL2 (Linux 4.11+ (**glibc 2.28**+ or **musl 1.2.5**+)) | x64 + ARM64     |

### **Quick Start Guide:**

<details>
<summary>Click to open</summary>

1. `Validate(path, flags)` returns a [`PathValidationResult`](SafePath/Library.cs#L372) record, which serves as a past snapshot/representation of a provided path.
   - Even if the representation is a millisecond in the past, by the time you access the result, the path may have had its contents swapped or even deleted.
   - This is a [TOCTOU](https://en.wikipedia.org/wiki/Time-of-check_to_time-of-use) (Time of Check Time of Use) race condition, that is accounted for using `ValidatePathHandle(path, flags)` which returns a [`ValidatedHandleResult`](SafePath/Library.ValidateHandle.cs#L119).

2. `ValidatePathHandle(path, flags)` solves the aforementioned TOCTOU race condition by:
   1. Identifying the `ValidationFlags` associated with the provided path.
   2. Validating that the `identified` flags match the `requested` flags.
   3. Validating the `SafeFileHandle` (file descriptor) returned by opening `path` matches the Inode value associated with the path's entry in the file system.

3. Never request a handle for a path that has not been passed to `ValidatePathHandle`.
   - Just because `Validate(path, flags).IsValid` is `true`, does not mean the handle has been validated.
   - Pass the `Handle` returned by `Validate(path, flags)` to `ValidatePathHandle(path, flags)`, then access the validated handle from `ValidatedHandleResult.Handle`.

4. A path that can't be opened is not an error. In such cases, `Handle` will be null and `FailureReason` will dictate the reason as to why. Exceptions are only thrown for invalid arguments, such as a null path, one that was modified/rejected, or one that exceeds the maximum supported length of the OS running SafePath.

</details>

## Examples

<details>
<summary><a href="README.md#validate"><strong>Validate()</strong></a></summary>

```cs
// The following example validates that the Unix user binary directory is indeed:
// - A directory
// - Reserved by the Unix file system.

using static SafePath.Library;

var path = "/usr/bin";

// Single flags are also supported.
// Below shows two flags being evaluated with a bitwise OR operator.
var flags = ValidationFlags.IsDirectory | ValidationFlags.IsReserved;
var result = Validate(path, flags);

Console.WriteLine($"Validation: {(result.IsValid ? "Passed" : "Failed")}");
```

```cs
// The following example validates that the Unix user binary directory is:
// - NOT a file
// - NOT a symlink.

using static SafePath.Library;

var path = "/usr/bin";

// Single flags are also supported.
// Below shows two flags being evaluated with a bitwise OR operator.
var flags = ValidationFlags.IsNotFile | ValidationFlags.IsNotSymlink;
var result = Validate(path, flags);

Console.WriteLine($"Validation: {(result.IsValid ? "Passed" : "Failed")}");
```

</details>

<details>
<summary><a href="README.md#validatepathhandle"><strong>ValidatePathHandle()</strong></a></summary>

```cs
using static SafePath.Library;

var path = "/home/username/somefile.txt";

var requestedFlags = ValidationFlags.IsFile | ValidationFlags.IsNotReserved;

// Ensuring the requested flags match the provided path.
// This returns a PathIdentity.
PathIdentity validated = Validate(path, requestedFlags);

// Ensuring the handle associated with validated.FullPath matches the inode representing the path's entry in the file system.
using ValidatedHandleResult opened = ValidatePathHandle(validated);

// Checking for a refusal and providing concrete reasoning, if so.
if (opened.Handle is null) {
    Console.WriteLine($"Refused: {opened.Validation.FailureReason}");
    return;
}

// Now that the handle has been validated, it is safe to open!
using var stream = new FileStream(opened.Handle, FileAccess.Read);
```

</details>

## [ValidationFlags](SafePath/Library.cs#L291)

<table class="fieldtable">
<tbody>
<tr><th>Flag</th><th>Description</th></tr>
<tr><td><strong>None</strong></td><td><p>No flags were requested or identified.</p></td></tr>
<tr><td><strong>IsNotBlockDevice</strong></td><td><p>Checks if the path doesn't represent a block device.</p></td></tr>
<tr><td><strong>IsNotDirectory</strong></td><td><p>Checks if the path doesn't represent a directory.</p></td></tr>
<tr><td><strong>IsNotFile</strong></td><td><p>Checks if the path doesn't represent a file.</p></td></tr>
<tr><td><strong>IsNotPipe</strong></td><td><p>Checks if the path doesn't represent a pipe (fifo).</p></td></tr>
<tr><td><strong>IsNotSymlink</strong></td><td><p>Checks if the path doesn't represent a symlink.</p></td></tr>
<tr><td><strong>IsNotSocket</strong></td><td><p>Checks if the path doesn't represent a Unix socket.</p></td></tr>
<tr><td><strong>IsNotReserved</strong></td><td><p>Checks if the path is not reserved by the current OS.</p></td></tr>
<tr><td><strong>IsBlockDevice</strong></td><td><p>Checks if the path represents a Unix block device.</p></td></tr>
<tr><td><strong>IsDirectory</strong></td><td><p>Checks if the path represents a directory.</p></td></tr>
<tr><td><strong>IsFile</strong></td><td><p>Checks if the path represents a file.</p></td></tr>
<tr><td><strong>IsPipe</strong></td><td><p>Checks if the path represents a named pipe (fifo).</p></td></tr>
<tr><td><strong>IsSymlink</strong></td><td><p>Checks if the path represents a symbolic link.</p></td></tr>
<tr><td><strong>IsSocket</strong></td><td><p>Checks if the path represents a Unix socket.</p></td></tr>
<tr><td><strong>IsReserved</strong></td><td><p>Checks if the path is reserved by the current OS.</p></td></tr>
</tbody>
</table>
