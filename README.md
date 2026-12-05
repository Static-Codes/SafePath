A lightweight C# lib for path classification and validation in .NET 10.

Coming in at only 22 kilobytes when compiled, its small but powerful, supporting Windows 10/11, macOS 14+, FreeBSD, and any Linux distro supporting .NET 10.

## Usage
```cs
// The following example validates that the Unix user binary directory is indeed a directory and is reserved by the Unix file system.
using static SafePath.Library;

var path = "/usr/bin";
var flags = ValidationFlags.IsDirectory | ValidationFlags.IsReserved;
var result = Validate(path, flags);

Console.WriteLine($"Validation: {result.IsValid ? \"Passed\" : \"Failed\""});
```

```cs
// The following example validates that the Unix user binary directory is NOT a file and NOT a symlink.
using static SafePath.Library;

var path = "/usr/bin";
var flags = ValidationFlags.IsNotFile | ValidationFlags.IsNotSymlink;
var result = Validate(path, flags);

Console.WriteLine($"Validation: {result.IsValid ? \"Passed\" : \"Failed\""});
```

#### **Note:** `Validate(path, flags)` returns a [`PathValidationResult`](SafePath/Library.cs#L100) record.

## Flags

<table class="fieldtable">
<tbody><tr><th colspan="2">Enumerator</th></tr><tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a6adf97f83acf6453d4a6a4b1070f3754" name="a160238cbac49b3f6a135c4ff5e799af2a6adf97f83acf6453d4a6a4b1070f3754"></a>None&nbsp;</td><td class="fielddoc"><p>No flags were requested or identified. </p></td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2ae235ca1a9c2185c8e8fe24f7fcc04879" name="a160238cbac49b3f6a135c4ff5e799af2ae235ca1a9c2185c8e8fe24f7fcc04879"></a>IsNotBlockDevice&nbsp;</td><td class="fielddoc"><p>Checks if the path doesn't represent a block device. </p>
</td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2af558261e63de3ccacda8164ded662070" name="a160238cbac49b3f6a135c4ff5e799af2af558261e63de3ccacda8164ded662070"></a>IsNotDirectory&nbsp;</td><td class="fielddoc"><p>Checks if the path doesn't represent a directory. </p>
</div>
</div><!-- fragment --> </td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2ade7fa1b008f2b58b58c94dc5ca3ed678" name="a160238cbac49b3f6a135c4ff5e799af2ade7fa1b008f2b58b58c94dc5ca3ed678"></a>IsNotFile&nbsp;</td><td class="fielddoc"><p>Checks if the path doesn't represent a file. </p>
</div><!-- fragment --> </td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2ae8bc3567c6025b7191b5ad98aa7e34d9" name="a160238cbac49b3f6a135c4ff5e799af2ae8bc3567c6025b7191b5ad98aa7e34d9"></a>IsNotPipe&nbsp;</td><td class="fielddoc"><p>Checks if the path doesn't represent a pipe (fifo). </p>
</div><!-- fragment --> </td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a379062bd2b22d444bd7e0ab792c3ce4e" name="a160238cbac49b3f6a135c4ff5e799af2a379062bd2b22d444bd7e0ab792c3ce4e"></a>IsNotSymlink&nbsp;</td><td class="fielddoc"><p>Checks if the path doesn't represent a symlink. </p>
</div><!-- fragment --> </td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2ae75fbc96be19ceec7dde12b1440d3472" name="a160238cbac49b3f6a135c4ff5e799af2ae75fbc96be19ceec7dde12b1440d3472"></a>IsNotSocket&nbsp;</td><td class="fielddoc"><p>Checks if the path doesn't represent a Unix socket. </p>
</div><!-- fragment --> </td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a92c16894bd21fbe05eb9801677aaafcb" name="a160238cbac49b3f6a135c4ff5e799af2a92c16894bd21fbe05eb9801677aaafcb"></a>IsNotReserved&nbsp;</td><td class="fielddoc"><p>Checks if the path is not reserved by one of the 4 supported OS. </p>
</div><!-- fragment --> </td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a5f11c0d118ccbbbef685a5142b00790e" name="a160238cbac49b3f6a135c4ff5e799af2a5f11c0d118ccbbbef685a5142b00790e"></a>IsBlockDevice&nbsp;</td><td class="fielddoc"><p>Checks if the path represents a Unix block device. </p>
</td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a55d41376c299624c303339e53b1cbf7a" name="a160238cbac49b3f6a135c4ff5e799af2a55d41376c299624c303339e53b1cbf7a"></a>IsDirectory&nbsp;</td><td class="fielddoc"><p>Checks if the path represents a directory. </p>
</div><!-- fragment --></td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2af8b9d7100214252910b24fad43c2008e" name="a160238cbac49b3f6a135c4ff5e799af2af8b9d7100214252910b24fad43c2008e"></a>IsFile&nbsp;</td><td class="fielddoc"><p>Checks if the path represents a file. </p>
</div><!-- fragment --></td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2af6adfb5759086fd4fdf386eed9c308b3" name="a160238cbac49b3f6a135c4ff5e799af2af6adfb5759086fd4fdf386eed9c308b3"></a>IsPipe&nbsp;</td><td class="fielddoc"><p>Checks if the path represents a named pipe (fifo). </p>
</td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2ae745351eb8bda4fd868287afc8d75181" name="a160238cbac49b3f6a135c4ff5e799af2ae745351eb8bda4fd868287afc8d75181"></a>IsSymlink&nbsp;</td><td class="fielddoc"><p>Checks if the path represents a symlink. </p>
</div><!-- fragment -->
</td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a4a00f4461a5a47a5931cfd86a2df4193" name="a160238cbac49b3f6a135c4ff5e799af2a4a00f4461a5a47a5931cfd86a2df4193"></a>IsSocket&nbsp;</td><td class="fielddoc"><p>Checks if the path represents a Unix socket. </p>
</td></tr>
<tr><td class="fieldname"><a id="a160238cbac49b3f6a135c4ff5e799af2a22682799760b155691dc169341891a65" name="a160238cbac49b3f6a135c4ff5e799af2a22682799760b155691dc169341891a65"></a>IsReserved&nbsp;</td><td class="fielddoc"><p>Checks if the path is reserved by one of the 4 supported OS. </p>
</td></tr>
</tbody></table>
