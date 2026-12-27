A lightweight lib for path classification and validation in .NET 10.

Coming in at only 40.4 kilobytes when compiled, it's small but powerful. 

## Supported Platforms
| Platform                                                                      | Architecture(s) |
|-------------------------------------------------------------------------------|-----------------|
| Windows 10/11                                                                 | x64 Only        |
| macOS 12+                                                                     | x64 + ARM64     |
| FreeBSD 12+                                                                    | x64 + ARM64     |
| Linux 4.11+ (**glibc 2.28**+ or **musl 1.2.5**+)                 | x64 + ARM64     |

* Note: WSL2 is also supported assuming the chosen distro has:
    - Linux Kernel 4.11+
    - Glibc 2.28+ or Musl 1.2.4+
    - libicu

## Usage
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

Console.WriteLine($"Validation: {result.IsValid ? \"Passed\" : \"Failed\""});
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

Console.WriteLine($"Validation: {result.IsValid ? \"Passed\" : \"Failed\""});
```

#### **Note:** `Validate(path, flags)` returns a [`PathValidationResult`](SafePath/Library.cs#L100) record.

## [ValidationFlags](SafePath/Library.cs#L28)

<table class="fieldtable">
<tbody><tr><th colspan="1">Flag</th><th colspan="2">Description</th></tr><tr><td><strong>None&nbsp;</strong></td><td><p>No flags were requested or identified. </p></td></tr>
<tr><td><strong>IsNotBlockDevice&nbsp;</strong></td><td><p>Checks if the path doesn't represent a block device. </p>
</td></tr>
<tr><td><strong>IsNotDirectory&nbsp;</strong></td><td><p>Checks if the path doesn't represent a directory. </p>
</div>
</div></td></tr>
<tr><td><strong>IsNotFile&nbsp;</strong></td><td><p>Checks if the path doesn't represent a file. </p>
</div></td></tr>
<tr><td><strong>IsNotPipe&nbsp;</strong></td><td><p>Checks if the path doesn't represent a pipe (fifo). </p>
</div></td></tr>
<tr><td><strong>IsNotSymlink&nbsp;</strong></td><td><p>Checks if the path doesn't represent a symlink. </p>
</div></td></tr>
<tr><td><strong>IsNotSocket&nbsp;</strong></td><td><p>Checks if the path doesn't represent a Unix socket. </p>
</div></td></tr>
<tr><td><strong>IsNotReserved&nbsp;</strong></td><td><p>Checks if the path is not reserved by one of the 4 supported OS. </p>
</div></td></tr>
<tr><td><strong>IsBlockDevice&nbsp;</strong></td><td><p>Checks if the path represents a Unix block device. </p>
</td></tr>
<tr><td><strong>IsDirectory&nbsp;</strong></td><td><p>Checks if the path represents a directory. </p>
</div></td></tr>
<tr><td><strong>IsFile&nbsp;</strong></td><td><p>Checks if the path represents a file. </p>
</div></td></tr>
<tr><td><strong>IsPipe&nbsp;</strong></td><td><p>Checks if the path represents a named pipe (fifo). </p>
</td></tr>
<tr><td><strong>IsSymlink&nbsp;</strong></td><td><p>Checks if the path represents a symbolic link. </p>
</div>
</td></tr>
<tr><td><strong>IsSocket&nbsp;</strong></td><td><p>Checks if the path represents a Unix socket. </p>
</td></tr>
<tr><td><strong>IsReserved&nbsp;</strong></td><td><p>Checks if the path is reserved by one of the 4 supported OS. </p>
</td></tr>
</tbody></table>
