A lightweight C# lib for path classification and validation in .NET 10.

Coming in at only 22 kilobytes when compiled, its small but powerful, supporting Windows 10/11, macOS 14+, FreeBSD, and any Linux distro supporting .NET 10.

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
<tbody><tr><th colspan="2">Enumerator</th></tr><tr><td>None&nbsp;</td><td><p>No flags were requested or identified. </p></td></tr>
<tr><td>IsNotBlockDevice&nbsp;</td><td><p>Checks if the path doesn't represent a block device. </p>
</td></tr>
<tr><td>IsNotDirectory&nbsp;</td><td><p>Checks if the path doesn't represent a directory. </p>
</div>
</div></td></tr>
<tr><td>IsNotFile&nbsp;</td><td><p>Checks if the path doesn't represent a file. </p>
</div></td></tr>
<tr><td>IsNotPipe&nbsp;</td><td><p>Checks if the path doesn't represent a pipe (fifo). </p>
</div></td></tr>
<tr><td>IsNotSymlink&nbsp;</td><td><p>Checks if the path doesn't represent a symlink. </p>
</div></td></tr>
<tr><td>IsNotSocket&nbsp;</td><td><p>Checks if the path doesn't represent a Unix socket. </p>
</div></td></tr>
<tr><td>IsNotReserved&nbsp;</td><td><p>Checks if the path is not reserved by one of the 4 supported OS. </p>
</div></td></tr>
<tr><td>IsBlockDevice&nbsp;</td><td><p>Checks if the path represents a Unix block device. </p>
</td></tr>
<tr><td>IsDirectory&nbsp;</td><td><p>Checks if the path represents a directory. </p>
</div></td></tr>
<tr><td>IsFile&nbsp;</td><td><p>Checks if the path represents a file. </p>
</div></td></tr>
<tr><td>IsPipe&nbsp;</td><td><p>Checks if the path represents a named pipe (fifo). </p>
</td></tr>
<tr><td>IsSymlink&nbsp;</td><td><p>Checks if the path represents a symbolic link. </p>
</div>
</td></tr>
<tr><td>IsSocket&nbsp;</td><td><p>Checks if the path represents a Unix socket. </p>
</td></tr>
<tr><td>IsReserved&nbsp;</td><td><p>Checks if the path is reserved by one of the 4 supported OS. </p>
</td></tr>
</tbody></table>
