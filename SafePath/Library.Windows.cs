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

using Microsoft.Win32.SafeHandles;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static SafePath.NativeError;

namespace SafePath;

/// Windows-specific hardening of <b><see cref="File.OpenHandle"/></b>. <br/> <br/> 
/// 
/// This exposes <b><see cref="TryOpenHandleNoFollow"/></b> whose syntax functionality matches the following Unix/Linux functions:
/// <list type="bullet">
///     <item><b><see cref="OpenAtManaged(string, int?, out SafeFileHandle)"/></b></item>
///     <item><b><see cref="OpenAtManaged(string, FileAccess, out SafeFileHandle)"/></b></item>
/// </list>
public static partial class Library
{
    
    internal const uint GENERIC_READ = 0x80000000;
    internal const uint GENERIC_WRITE = 0x40000000;


    /// <summary>
    /// Opens a file or device, only if it exists. <br/>
    /// If the specified file or device does not exist, the function fails and the last-error code is set to <see cref="ERROR_FILE_NOT_FOUND"/>.
    /// </summary>
    /// <remarks> https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew#:~:text=OPEN%5FEXISTING,-3 </remarks>
    internal const uint OPEN_EXISTING = 3;

    

    /// <summary> Equivalent to <c>FILE_SHARE_DELETE (0x4) | FILE_SHARE_READ (0x1) | FILE_SHARE_WRITE (0x2)</c> </summary>
    /// <remarks> Used by <see cref="CreateFileWNativeWindows"/> in <see cref="TryOpenHandleNoFollow"/> </remarks>
    internal const uint FILE_SHARE_READ_WRITE_DELETE = (uint)(FileShare.Delete | FileShare.ReadWrite);

    /// <summary> The file does not have other attributes set. This attribute is valid only if used alone.  </summary>
    /// <remarks> 
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew#:~:text=FILE%5FATTRIBUTE%5FNORMAL,-128
    /// </remarks>
    internal const uint FILE_ATTRIBUTE_NORMAL = 0x80;

    /// <summary>
    /// The file is being opened or created for a backup or restore operation. <br/> 
    /// You must set this flag to obtain a handle to a directory. <br/>
    /// A directory handle can be passed to some functions instead of a file handle.
    /// </summary>
    /// <remarks>
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew#:~:text=FILE%5FFLAG%5FBACKUP%5FSEMANTICS
    /// </remarks>
    internal const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
    
    /// <summary>
    /// Instructs Windows NTFS object manager to return a handle to the reparse point, instead of following a link to the final target.
    /// </summary>
    /// <remarks>
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew#:~:text=FILE%5FFLAG%5FOPEN%5FREPARSE%5FPOINT
    /// </remarks>
    internal const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000;

    /// <summary>
    /// Instructs <see cref="CreateFileWNativeWindows"/> Security Quality of Service (SQOS) information is present in <c>dwFlagsAndAttributes</c>
    /// </summary>
    /// <remarks> Reference: https://github.com/wine-mirror/wine/blob/master/include/winbase.h#L607 </remarks>
    private const uint SECURITY_SQOS_PRESENT = 0x00100000;

    /// <summary> Stops a named pipe server from any impersonation and limits the caller to identification. </summary>
    /// <remarks> References: 
    /// <list type="bullet">
    /// <item> https://learn.microsoft.com/en-us/windows/win32/ipc/impersonating-a-named-pipe-client </item>
    /// <item> https://learn.microsoft.com/en-us/windows/win32/secauthz/impersonation-levels </item>
    /// <item> https://learn.microsoft.com/en-us/dotnet/api/system.security.principal.tokenimpersonationlevel?view=net-10.0 </item>
    /// </list>
    /// </remarks>
    private const uint SECURITY_IDENTIFICATION = 0x00010000; // 65536
    
    #pragma warning disable CS0419
    /// <summary>
    /// A managed representation of the return values from <see cref="GetFileInformationByHandleExNativeWindows"/> 
    /// </summary>
    #pragma warning restore CS0419
    internal enum WindowsFileType : uint
    {
        FILE_TYPE_UNKNOWN = 0x0000,
        FILE_TYPE_DISK = 0x0001,
        FILE_TYPE_CHAR = 0x0002,
        FILE_TYPE_PIPE = 0x0003
    }
    

    

    # region Windows Reparse Tags for UNIX

    /// <summary> Used to represent a UNIX domain socket. </summary>
    /// <remarks> Reference: https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-fscc/c8e77b37-3909-4fe6-a4ea-2b9d423b1ee4#:~:text=IO%5FREPARSE%5FTAG%5FAF%5FUNIX </remarks>
    internal const uint IO_REPARSE_TAG_AF_UNIX = 0x80000023;

    /// <summary> Used by the Windows Subsystem for Linux (WSL) to represent a UNIX FIFO (named pipe). </summary>
    /// <remarks> Reference: https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-fscc/c8e77b37-3909-4fe6-a4ea-2b9d423b1ee4#:~:text=IO%5FREPARSE%5FTAG%5FLX%5FFIFO </remarks>
    internal const uint IO_REPARSE_TAG_LX_FIFO = 0x80000024;

    /// <summary> Used by the Windows Subsystem for Linux (WSL) to represent a UNIX character special file. </summary>
    /// <remarks> Reference: https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-fscc/c8e77b37-3909-4fe6-a4ea-2b9d423b1ee4#:~:text=IO%5FREPARSE%5FTAG%5FLX%5FCHR </remarks>
    internal const uint IO_REPARSE_TAG_LX_CHR  = 0x80000025;

    /// <summary> Used by the Windows Subsystem for Linux (WSL) to represent a UNIX block special file. </summary>
    /// <remarks> https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-fscc/c8e77b37-3909-4fe6-a4ea-2b9d423b1ee4#:~:text=IO%5FREPARSE%5FTAG%5FLX%5FBLK </remarks>   
    private const uint IO_REPARSE_TAG_LX_BLK  = 0x80000026;

    #endregion

    # region Windows Transparent Reparse Tags

    // Tags whose files are still ordinary files with transparent content.
    internal const uint IO_REPARSE_TAG_SIS          = 0x80000007;
    internal const uint IO_REPARSE_TAG_DEDUP        = 0x80000013;
    internal const uint IO_REPARSE_TAG_WOF          = 0x80000017;
    internal const uint IO_REPARSE_TAG_STORAGE_SYNC = 0x8000001E;
    internal const uint IO_REPARSE_TAG_PROJFS       = 0x9000001C;

    # endregion

    /// <summary> Used to check the result of the bitwise operation done in <see cref="IsCloudTag"/> </summary>
    internal const uint IO_REPARSE_TAG_CLOUD = 0x9000001A;

    /// <summary>
    /// Used to validate bits 12-15 of a reparse point tag against <c>IO_REPARSE_TAG_CLOUD</c> through <c>IO_REPARSE_TAG_CLOUD_F</c>
    /// </summary>
    /// <remarks> The result of a bitwise NOT operation on <c>0x0000F000</c></remarks>
    internal const int CLOUD_TAG_BITMASK = -0xF001;

    /// <summary> The enum member of <c>FileIdInfo</c> from the Win32 <c>_FILE_INFO_BY_HANDLE_CLASS</c> </summary>
    /// <remarks> 
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/minwinbase/ne-minwinbase-file_info_by_handle_class
    /// </remarks>
    internal const int FileAttributeTagInfoClass = 9;

    /// <summary> The enum member of <c>FileIdInfo</c> from the Win32 <c>_FILE_INFO_BY_HANDLE_CLASS</c> </summary>
    /// <remarks> 
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/minwinbase/ne-minwinbase-file_info_by_handle_class
    /// </remarks>
    internal const int FileIdInfoClass = 18;

    /// <summary>
    /// Covers the following tags using <see cref="CLOUD_TAG_BITMASK"/> which checks bits 12-15:
    /// <list type="bullet">
    ///     <item><c>IO_REPARSE_TAG_CLOUD  </c> - <c>0x9000001A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_1</c> - <c>0x9000101A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_2</c> - <c>0x9000201A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_3</c> - <c>0x9000301A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_4</c> - <c>0x9000401A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_5</c> - <c>0x9000501A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_6</c> - <c>0x9000601A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_7</c> - <c>0x9000701A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_8</c> - <c>0x9000801A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_9</c> - <c>0x9000901A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_A</c> - <c>0x9000A01A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_B</c> - <c>0x9000B01A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_C</c> - <c>0x9000C01A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_D</c> - <c>0x9000D01A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_E</c> - <c>0x9000E01A</c> </item>
    ///     <item><c>IO_REPARSE_TAG_CLOUD_F</c> - <c>0x9000F01A</c> </item>
    /// </list>
    /// </summary>
    /// <remarks> 
    /// Reference: https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-fscc/c8e77b37-3909-4fe6-a4ea-2b9d423b1ee4 
    /// </remarks>
    /// <param name="tag">
    /// The reparse point value used in a bitwise AND operation, then compared against <see cref="IO_REPARSE_TAG_CLOUD"/>. 
    /// </param>
    /// <returns><c>true</c> if <paramref name="tag"/> is a cloud tag, otherwise <c>false</c>.</returns>
    internal static bool IsCloudTag(uint? tag) => tag is not null && (tag & CLOUD_TAG_BITMASK) == IO_REPARSE_TAG_CLOUD;

    /// <summary>
    /// Covers the following tags using the bitmask <see name="REPARSE_TAG_NAME_SURROGATE"/> which checks bit 29 of tag is set (non-zero).
    /// 
    /// <list type="bullet">
    ///     <item><c>IO_REPARSE_TAG_MOUNT_POINT      </c> - <c>0xA0000003</c> </item>
    ///     <item><c>IO_REPARSE_TAG_SYMLINK          </c> - <c>0xA000000C</c> </item>
    ///     <item><c>IO_REPARSE_TAG_LX_SYMLINK       </c> - <c>0xA000001D</c> </item>
    ///     <item><c>IO_REPARSE_TAG_IIS_CACHE        </c> - <c>0xA0000010</c> </item>
    ///     <item><c>IO_REPARSE_TAG_GLOBAL_REPARSE   </c> - <c>0xA0000019</c> </item>
    ///     <item><c>IO_REPARSE_TAG_WCI_LINK         </c> - <c>0xA0000027</c> </item>
    ///     <item><c>IO_REPARSE_TAG_WCI_LINK_1       </c> - <c>0xA0001027</c> </item>
    ///     <item><c>IO_REPARSE_TAG_WCI_TOMBSTONE    </c> - <c>0xA000001F</c> </item>
    ///     <item><c>IO_REPARSE_TAG_PROJFS_TOMBSTONE </c> - <c>0xA0000022</c> </item>
    /// </list>
    /// </summary>
    /// <param name="tag">
    /// The reparse point value used in a bitwise AND operation, then compared against zero. 
    /// </param>
    /// <returns><c>true</c> if <paramref name="tag"/> is a link tag, otherwise <c>false</c>.</returns>
    internal static bool IsLinkTag(uint? tag) => tag is not null && (tag & REPARSE_TAG_NAME_SURROGATE) != 0;

    /// <summary>
    /// Covers the following tags using the bitmask <see name="REPARSE_TAG_NAME_SURROGATE"/> which checks bits 12-15:
    /// 
    /// <list type="bullet">
    ///     <item><c>IO_REPARSE_TAG_DEDUP              </c> - <c>0x80000013</c> </item>
    ///     <item><c>IO_REPARSE_TAG_WOF                </c> - <c>0x80000017</c> </item>
    ///     <item><c>IO_REPARSE_TAG_STORAGE_SYNC       </c> - <c>0x8000001E</c> </item>
    ///     <item><c>IO_REPARSE_TAG_PROJFS             </c> - <c>0x9000001C</c> </item>
    ///     <item><c>IO_REPARSE_TAG_SIS                </c> - <c>0x80000007</c> </item>
    /// </list>
    /// </summary>
    /// <param name="tag">
    /// The reparse point value used in a bitwise AND operation, then compared against zero. 
    /// </param>
    /// <returns><c>true</c> if <paramref name="tag"/> is a link tag, otherwise <c>false</c>.</returns>
    internal static bool IsTransparentTag(uint? tag) => tag is { } t && t is 
                                                       IO_REPARSE_TAG_DEDUP or
                                                       IO_REPARSE_TAG_WOF or
                                                       IO_REPARSE_TAG_STORAGE_SYNC or
                                                       IO_REPARSE_TAG_PROJFS or
                                                       IO_REPARSE_TAG_SIS;
    /// <summary>
    /// Attempts to resolve the <see cref="UnixFileType"/> associated with <paramref name="tag"/> if <paramref name="attributes"/> has a <see cref="FileAttributes.ReparsePoint"/> set.
    /// </summary>
    /// <param name="attributes">The <see cref="FileAttributes"/> associated with a given path. </param>
    /// <param name="tag">The reparse tag from the NTFS Reparse Point on <paramref name="attributes"/>. </param>
    /// <returns>
    /// One of the following values: <br/>
    /// <list type="bullet">
    ///     <item> <see cref="IO_REPARSE_TAG_AF_UNIX"/> </item>
    ///     <item> <see cref="IO_REPARSE_TAG_LX_FIFO"/> </item>
    ///     <item> <see cref="IO_REPARSE_TAG_LX_CHR"/> </item>
    ///     <item> <see cref="IO_REPARSE_TAG_LX_BLK"/> </item>
    /// </list>
    /// </returns>
    internal static UnixFileType? SpecialTypeOf(FileAttributes attributes, uint tag) =>
        !attributes.HasFlag(FileAttributes.ReparsePoint) ? null : tag switch {
            IO_REPARSE_TAG_AF_UNIX => UnixFileType.DomainSocket,
            IO_REPARSE_TAG_LX_FIFO => UnixFileType.Fifo,
            IO_REPARSE_TAG_LX_CHR  => UnixFileType.CharacterDevice,
            IO_REPARSE_TAG_LX_BLK  => UnixFileType.BlockDevice,
            _ => null };

    /// <summary> 
    /// This attribute is set on reparse tags that point to another path on disk, including, but not limited to symlinks. 
    /// </summary>
    internal const uint REPARSE_TAG_NAME_SURROGATE = 0x20000000;
    
    /// <summary> The data resolved from a Windows Handle. </summary>
    /// <remarks><paramref name="Identifier"/> is 0 if the file system supplies no <see cref="FileIdInfo"/>. <br/>
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/fileio/reparse-point-tags 
    /// </remarks>
    /// <param name="Attributes">The <see cref="FileAttributes"/>(s) from the file represented by the current handle. </param>
    /// <param name="VolumeSerialNumber">
    /// The identifier of the device where the file is stored. <br/>
    /// This is equivalent to POSIX's <see cref="Stat.st_dev"/> value.
    /// </param>
    /// <param name="Identifier">
    /// The identifier for the file system entry associated with the file on disk. <br/>
    /// This is equivalent to POSIX's <see cref="Stat.st_ino"/> value. 
    /// </param>
    /// <param name="ReparseTag">The reparse point bits; </param>
    /// <param name="IsSymlink">Whether or not the handle is associated with a symlink to a final target.</param>
    /// <param name="IsRemoteFile">Whether or not handle is associated with a remote file. </param>
    internal readonly record struct WindowsHandleInfo(
        FileAttributes Attributes,
        ulong VolumeSerialNumber, 
        UInt128 Identifier,
        uint? ReparseTag = null,
        bool? IsSymlink = null,
        bool? IsRemoteFile = false
    )
    {
        /// <summary>
        /// The <see cref="UnixFileType"/> set by the file's reparse tag, or <c>null</c> if unset. <br/>
        /// Only set for:
        /// <list type="typedef">
        ///     <term> <b>IO_REPARSE_TAG_AF_UNIX</b> </term>
        ///     <description> <b><see cref="UnixFileType.DomainSocket"/></b></description> <br/>
        /// 
        ///     <term><b>IO_REPARSE_TAG_LX_FIFO</b></term> 
        ///     <description> <b><see cref="UnixFileType.Fifo"/></b></description>  <br/>
        /// 
        ///     <term><b>IO_REPARSE_TAG_LX_CHR </b></term> 
        ///     <description> <b><see cref="UnixFileType.CharacterDevice"/></b> </description> <br/> 
        /// 
        ///     <term><b>IO_REPARSE_TAG_LX_BLK </b></term> 
        ///     <description> <b><see cref="UnixFileType.BlockDevice"/></b> </description>
        /// </list>
        /// Regular files, directories and links are not included.
        /// </summary>
        public UnixFileType? SpecialType => 
            ReparseTag is null ? null :  
                SpecialTypeOf(Attributes, (uint)ReparseTag);
    }

    /// <summary> 
    /// This function serves as a defensive extension of <see cref="File.OpenHandle"/>. <br/>
    /// An attempt to open <paramref name="fullPath"/> is made, without following a symlink in the final path segment. 
    /// </summary>
    /// <remarks> Any parents segments of the final path are still followed, caller be warned. <br/>
    /// <paramref name="fullPath"/> must not be a device path. 
    /// </remarks>
    /// <param name="fullPath">The absolute path whose handle will be attempted to open</param>
    /// <param name="access">
    /// The requested access, passing <c>0</c> will allow metadata resolution without providing read/write access.
    /// </param>
    /// <param name="flags"></param>
    /// <param name="handle">
    /// A managed <see cref="SafeFileHandle"/> associated with <paramref name="fullPath"/>, or <c>null</c> if an error occurred. 
    /// </param>
    /// <param name="error"> The last returned Windows error, or zero if no error occurred. </param>
    [SupportedOSPlatform("windows")]
    internal static bool TryOpenHandleNoFollow(
        string fullPath, uint access, uint flags, 
        out SafeFileHandle? handle, out int error
    )
    {
        var _handle = CreateFileWNativeWindows(
            fullPath,
            access,
            FILE_SHARE_READ_WRITE_DELETE,
            IntPtr.Zero,
            OPEN_EXISTING,
            flags | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION,
            IntPtr.Zero
        );

        if (_handle.IsInvalid)
        {
            error = Marshal.GetLastPInvokeError();
            _handle.Dispose();
            handle = null;
            return false;
        }

        handle = _handle;
        error = 0;
        return true;
    }

    /// <summary> 
    /// Retrieves a <see cref="FileAttributeTagInfo"/> from <paramref name="handle"/> containing a reparse tag and identity of the path. 
    /// </summary>
    /// <param name="handle"> The <see cref="SafeFileHandle"/> whos underlying information is to be queried. </param> 
    /// <param name="info"> A <see cref="WindowsHandleInfo"/> object resolved from <paramref name="handle"/>. </param> 
    /// <returns><c>true</c> if <paramref name="info"/> was populated, otherwise <c>false</c>. </returns>
    [SupportedOSPlatform("windows")]
    internal static bool TryGetHandleInfoWindows(SafeFileHandle handle, out WindowsHandleInfo info)
    {
        info = default;

        if (handle.IsClosed || handle.IsInvalid || GetFileTypeNativeWindows(handle) != WindowsFileType.FILE_TYPE_DISK) { return false; }

        var hasFileInfo = GetFileInformationByHandleExNativeWindows(
            handle, 
            FileAttributeTagInfoClass, 
            out FileAttributeTagInfo tag,
            (uint)Marshal.SizeOf<FileAttributeTagInfo>()
        );

        if (!hasFileInfo) { return false; }

        hasFileInfo = GetFileInformationByHandleExNativeWindows(
            handle, 
            FileIdInfoClass, 
            out FileIdInfo fileIdInfo, 
            (uint)Marshal.SizeOf<FileIdInfo>()
        );

        // Setting default on failure ensures that classification remains functional and the handle closes after failing validation.
        if (!hasFileInfo) { fileIdInfo = default; }

        info = new WindowsHandleInfo
        (
            Attributes: (FileAttributes)tag.Attributes,
            VolumeSerialNumber: fileIdInfo.VolumeSerialNumber,
            Identifier: fileIdInfo.Identifier,
            tag.ReparseTag
        );

        return true;
    }

    /// <summary> 
    /// Calls <see cref="TryOpenHandleNoFollow"/> and parses the return values if successful a <see cref="WindowsHandleInfo"/> is built. 
    /// </summary>
    /// <remarks> Called by <see cref="GetPathIdentity"/>. </remarks>
    /// <param name="fullPath">The absolute path whose handle will be attempted to open. </param>
    /// <exception cref="FileNotFoundException"/>
    /// <exception cref="UnauthorizedAccessException"/>
    /// <exception cref="IOException"/>
    [SupportedOSPlatform("windows")]
    internal static WindowsHandleInfo GetWindowsPathInfo(string fullPath)
    {
        bool isSymlink;

        // To avoid unexpected behavior devices and named pipes are not opened.
        if (!IsWindowsDeviceNamespace(fullPath) && !HasWindowsReservedDeviceName(fullPath))
        {
            var flags = FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT;
            
            // Setting access to zero allows for metadata resolution without the handle being opened.
            // The BACKUP_SEMENATICS flag is required when querying a directory.
            if (TryOpenHandleNoFollow(fullPath, access: 0, flags, out var handle, out var error))
            {
                using (handle) {
                    if (!TryGetHandleInfoWindows(handle!, out var info)) {
                        throw new IOException("Failed to query the opened handle.");
                    }

                    isSymlink = 
                        info.Attributes.HasFlag(FileAttributes.ReparsePoint) && 
                        IsLinkTag(info.ReparseTag); 
                        
                    return new WindowsHandleInfo(
                        info.Attributes,
                        info.VolumeSerialNumber,
                        info.Identifier,
                        info.ReparseTag,
                        isSymlink
                    );
                }
            }

            if (error is (int)ERROR_FILE_NOT_FOUND or (int)ERROR_PATH_NOT_FOUND) {
                throw new FileNotFoundException(null, fullPath);
            }

            if (error is not (ERROR_ACCESS_DENIED or ERROR_SHARING_VIOLATION)) {
                // This is the HRESULT that the BCL uses for a Win32 error.
                throw new IOException($"CreateFileW failed with Windows error {error}.", unchecked((int)0x80070000) | error);
            }
        }

        // If the path cannot be opened, or its handle is invalid, a WindowsHandleInfo is built using only the resolved FileAttributes.
        var attributes = File.GetAttributes(fullPath);
        isSymlink = IsWindowsReparsePoint(fullPath, attributes);

        return new WindowsHandleInfo(attributes, VolumeSerialNumber: 0, Identifier: 0, ReparseTag: null, isSymlink);
    }

    /// <summary>
    /// An attempt to open <paramref name="fullPath"/> is made with <see cref="TryOpenHandleNoFollow(string, uint, uint, out SafeFileHandle?, out int)"/> 
    /// the associated handle is assigned to <paramref name="handle"/>. </summary>
    /// <remarks> Notes: 
    /// <list type="bullet">
    /// <item>
    /// If <paramref name="fullPath"/> is a remote resource, a second handle is required (while the first is still open) to properly stream the contents. <br/><br/>
    /// A remote resource in this context is defined as a file stored with a synced cloud provider (OneDrive, Dropbox, Google Drive, etc), or on a shared chunk volume (through Windows Server Deduplication).
    /// </item>
    /// 
    /// <item> 
    /// <paramref name="handle"/> may be null, the caller must check this, then call <see cref="SafeFileHandleMatchesFullPath"/>. 
    /// </item>
    /// </list>
    /// <br/>
    /// Reference: https://learn.microsoft.com/en-us/windows-server/storage/data-deduplication/understand
    /// </remarks>
    /// <param name="fullPath">The absolute path whose handle will be attempted to open. </param>
    /// <param name="access">
    /// The requested access, passing <c>0</c> will allow metadata resolution without providing read/write access.
    /// </param>
    /// <param name="handle">
    /// A managed <see cref="SafeFileHandle"/> associated with <paramref name="fullPath"/>, or <c>null</c> if an error occurred. 
    /// </param>  
    /// <returns> Zero on success, otherwise the last known Windows error code. </returns>
    [SupportedOSPlatform("windows")]
    internal static int OpenForAccessWindows(string fullPath, FileAccess access, out SafeFileHandle? handle)
    {
        var desiredAccess = access switch
        {
            FileAccess.Read => GENERIC_READ,
            FileAccess.Write => GENERIC_WRITE,
            FileAccess.ReadWrite => GENERIC_READ | GENERIC_WRITE,
            _ => throw new ArgumentOutOfRangeException(nameof(access))
        };

        var flags = FILE_ATTRIBUTE_NORMAL | FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS;

        var hasOpenedHandle = TryOpenHandleNoFollow(fullPath, desiredAccess, flags, out handle, out var error);

        if (!hasOpenedHandle) { return error; }

        var keepHandle = false;
        try
        {
            if (!TryGetHandleInfoWindows(handle!, out var originalHandleInfo)) { return ERROR_CANT_ACCESS_FILE; }

            if (!originalHandleInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) { 
                keepHandle = true; 
                return 0; 
            }

            var reparseTagIsInaccessible = (originalHandleInfo.ReparseTag & REPARSE_TAG_NAME_SURROGATE) != 0;

            if (reparseTagIsInaccessible) { return ERROR_CANT_ACCESS_FILE; }

            if (originalHandleInfo.SpecialType is not null) { return ERROR_CANT_ACCESS_FILE; }

            var tag = originalHandleInfo.ReparseTag ?? 0;

            var isCloudOrTransparent = IsCloudTag(tag) || IsTransparentTag(tag);

            if (!isCloudOrTransparent) { return ERROR_CANT_ACCESS_FILE; }

            
            // The remaining code handles two edge cases:
            // 1. Files stored via the Windows Cloud Filter API through a provider such as OneDrive, Dropbox, Google Drive.
            //   - These files retain their pre-upload attributes, but their contents are stored on the servers of a given provider.
            //   - To properly retrieve remote content, the reparse point must be opened normally, and then the content can be streamed.
            //
            // 2. Files stored via Windows Server DeDuplication similarly contain multiple reparse points. 
            //   - These reparse points each point to a unique chunk of the given file.
            //   - Reference: https://learn.microsoft.com/en-us/windows-server/storage/data-deduplication/understand

            flags = FILE_ATTRIBUTE_NORMAL;
            
            if (!TryOpenHandleNoFollow(fullPath, desiredAccess, flags, out var reopenedHandle, out error)) { 
                return error; 
            }

            var hasReopenedHandleInfo = TryGetHandleInfoWindows(reopenedHandle!, out var reopenedHandleInfo);

            if (!hasReopenedHandleInfo)
            {
                reopenedHandle!.Dispose();
                return ERROR_CANT_ACCESS_FILE;
            }
            var isUnsetHandle = originalHandleInfo.Identifier == UInt128.Zero;
            var hasMismatchingHandle = reopenedHandleInfo.Identifier != originalHandleInfo.Identifier ||
                                       reopenedHandleInfo.VolumeSerialNumber != originalHandleInfo.VolumeSerialNumber;
            
            if (isUnsetHandle || hasMismatchingHandle)
            {
                reopenedHandle!.Dispose();
                return ERROR_CANT_ACCESS_FILE;
            }


            handle!.Dispose();
            handle = reopenedHandle;
            keepHandle = true;
            return 0;
        }

        finally
        {
            if (!keepHandle) { 
                handle?.Dispose(); 
                handle = null; 
            }
        }
    }

    /// <summary> 
    /// Parses <paramref name="path"/> to determine whether or not it's an admin share on the current Windows host. <br/>
    /// This parsing doesn't require a share name lookup. <br/>
    /// If <paramref name="path"/> is an admin share, it's sanitized and its local path is returned. <br/>
    /// </summary>
    /// <remarks> For example: <c>\\127.0.0.1\C$\Windows</c> becomes <c>C:\Windows</c>. </remarks>
    /// <param name="path">An absolute Windows path.</param>
    /// <param name="machineName">The name identifier assigned to the current Windows machine during installation.</param>
    /// <param name="windowsDirectory">The Windows installation directory that <c>ADMIN$</c> shares point to. </param>
    /// <returns>
    /// The localized path on disk that is represented by the admin share, or <c>null</c> if <paramref name="path"/> is not an admin share.
    /// </returns>
    internal static string? LocalizeWindowsAdminShare(string path, string machineName, string windowsDirectory)
    {
        path = path.Replace('/', '\\');

        // If the path doesn't start with the ADS prefix, it clearly isn't an ADS.
        if (!path.StartsWith(@"\\", StringComparison.Ordinal)) { return null; }

        var segments = path[2..].Split('\\', 3);
        
        // If the path is less than 2 chars in length it cannot contain the ADS prefix.
        // Additionally, if the path is not a network path, then it cannot be an ADS.
        if (segments.Length < 2 || !IsLocalHost(segments[0], machineName)) { return null; }

        var remainingPath = segments.Length == 3 ? 
                                segments[2].TrimStart('\\') : 
                                string.Empty;

        var shareName = segments[1];

        if (shareName.Equals("ADMIN$", StringComparison.OrdinalIgnoreCase)) { 
            return 
                remainingPath.Length == 0 ? 
                    windowsDirectory : 
                    $@"{windowsDirectory}\{remainingPath}"; 
        }

        var isRootShare = 
            shareName.Length == 2 && 
            shareName[1] == '$' && 
            char.IsAsciiLetter(shareName[0]);

        var localizedPath = isRootShare ? 
            $@"{shareName[0]}:\{remainingPath}" : 
            null;

        return localizedPath;
    }

    /// <summary> Removes a Windows alternate data stream suffix, if present. </summary>
    /// <remarks> If <c>C:\Windows:stream-name</c> is provided, then <c>C:\Windows</c> is returned. </remarks>
    /// <param name="path">The path to evaluate for a Windows ADS suffix.</param>
    /// <returns><paramref name="path"/> up to the first colon proceeding the drive letter.</returns>
    [SupportedOSPlatform("windows")]
    private static string RemoveAlternativeDataStreamSuffix(string path)
    {   
        // Named drive paths, device paths, and network paths (including UNC) aren't modified.
        if (path.Length >= 2 && path[1] == ':' && char.IsLetter(path[0]))
        {
            var streamIndex = path.IndexOf(':', 2);
            return streamIndex < 0 ? 
                path : 
                path[..streamIndex];
        }
        return path;
    }

    /// <summary>
    /// Determines whether or not <paramref name="host"/> is a local/loopback host address.
    /// </summary>
    /// <param name="host">The address to use for determination.</param>
    /// <param name="machineName">The name identifier assigned to the current Windows machine during installation.</param>
    /// <returns><c>true</c> if <paramref name="host"/> is a local/loopback host address, otherwise <c>false</c></returns>
    private static bool IsLocalHost(string host, string machineName)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            host.Equals(machineName, StringComparison.OrdinalIgnoreCase) ||
            host.StartsWith(machineName + ".", StringComparison.OrdinalIgnoreCase)) { return true; }

        if (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address)) { return true; }

        const string ipv6LiteralSuffix = ".ipv6-literal.net";
        
        if (!host.EndsWith(ipv6LiteralSuffix, StringComparison.OrdinalIgnoreCase)) { return false; }

        // UNC ipv6 hostnames on Windows aren't parsable by default using IPAddress.
        // "::1" is written as "--1" and "s" is written as "%" in IPV6 format.
        // The code below is ensuring compatibility in such a case.
        var sanitizedHost = 
            host[..^ipv6LiteralSuffix.Length]
                .Replace('-', ':')
                .Replace('s', '%');
                
        return IPAddress.TryParse(sanitizedHost, out var ipv6AddressObj) && IPAddress.IsLoopback(ipv6AddressObj);

    }

    /// <summary> 
    /// Recursively follows all links in <paramref name="fullPath"/>, including those whose target does not exist yet. 
    /// </summary>
    /// <remarks>
    /// <b>Notes:</b> <br/>
    /// <list type="bullet"/>
    /// <item>This function does <b>NOT</b> open a link, it only reads the target's metadata from the file system. </item>
    /// <item>A target on another machine is not modified, to avoid network requests. </item>
    /// <item>This function describes a past representation much like <see cref="Validate"/>.</item>
    /// </remarks>
    /// <returns>
    /// A path with no links in it, otherwise <c>null</c>, if a link is unreadable or <see cref="MaxLinkDepth"/> is reached.
    /// </returns>
    internal static string? ResolveLinks(string fullPath)
    {
        char[] separators = OperatingSystem.IsWindows() ? ['\\', '/'] : ['/'];

        var currentLink = Path.GetPathRoot(fullPath) ?? string.Empty;
        
        var incomingLinks = new Stack<string>(
            fullPath[currentLink.Length..]
                .Split(separators, StringSplitOptions.RemoveEmptyEntries)
                .Reverse()
        );

        var currentDepth = 0;

        while (incomingLinks.TryPop(out var currentSegment) && currentDepth < MaxLinkDepth)
        {
            // Ignoring single dots.
            if (currentSegment == ".") { continue; }

            // The presence of a double-dot in the currentSegment indicates the parent of currentSegment path to use.
            // In the words of the late Jerry Springer, "You are NOT the father!"
            if (currentSegment == "..") { 
                currentLink = Path.GetDirectoryName(currentLink) ?? currentLink; 
                continue; 
            }

            var nextLink = Path.Combine(currentLink, currentSegment);
            
            string? target;

            try { 
                target = new FileInfo(nextLink).LinkTarget; 
            }
            
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }

            if (target is null) { 
                currentLink = nextLink; 
                continue; 
            }
            
            if (++currentDepth > MaxLinkDepth) { return null; }

            var targetRootPath = Path.GetPathRoot(target) ?? string.Empty;
            
            if (targetRootPath.Length > 0) 
            { 
                currentLink = 
                    Path.IsPathFullyQualified(target) ? 
                        targetRootPath : 
                        Path.GetPathRoot(Path.GetFullPath(target, currentLink))!; 
            }

            // Unlike path traversal which is FIFO, Stack<T> is LIFO, therefore the segments must be reversed to prevent misalignment.
            var remainingTargetSegments = 
                target[targetRootPath.Length..]
                    .Split(separators, StringSplitOptions.RemoveEmptyEntries)
                    .Reverse(); 

            foreach (var segment in remainingTargetSegments) { 
                incomingLinks.Push(segment); 
            }

            var hasUncOrDevicePrefix = currentLink.StartsWith(@"\\", StringComparison.Ordinal);

            if (OperatingSystem.IsWindows() && hasUncOrDevicePrefix) {
                return Path.Combine([currentLink, .. incomingLinks]);
            }
        }

        return currentLink;
    }

    /// <summary>
    /// A managed representation of Windows <c>FILE_ATTRIBUTE_TAG_INFO</c>. 
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-file_attribute_tag_info
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FileAttributeTagInfo
    {
        /// <summary> The file attribute information. </summary>
        public uint Attributes;
        
        /// <summary> The reparse tag. </summary>
        public uint ReparseTag;
    }

    /// <summary>
    /// A managed representation of Windows <c>FILE_ID_INFO</c>. 
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/ns-fileapi-file_id_info
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FileIdInfo
    {
        /// <summary> The serial number of the volume where the file is stored. </summary>
        /// <remarks> This is the windows equivalent of <see cref="Stat.st_dev"/> </remarks>
        public ulong VolumeSerialNumber;

        /// <summary> The first 64 bits of <see cref="Identifier"/>. </summary>
        public ulong Low;

        /// <summary> The last 64 bits of <see cref="Identifier"/> </summary>
        public ulong High;

        /// <summary>
        /// A 128-bit identifer that is unique to the file system object whose information is contained in this struct. <br/>
        /// This is the windows equivalent of <see cref="Stat.st_ino"/>
        /// </summary>
        public readonly UInt128 Identifier => new(High, Low);
    }

    # region Native Windows Calls

    /// <summary> A native <c>GetFinalPathNameByHandleW</c> call on Windows X64 machines. </summary>
    /// <param name="hFile">A handle to a file or directory.</param>
    /// <param name="lpszFilePath">A pointer to a buffer that receives the path of hFile.</param>
    /// <param name="cchFilePath">The size of lpszFilePath, in TCHARs. This value must include a NULL termination character.</param>
    /// <param name="dwFlags">
    /// Supported flags
    /// <list type="bullet">
    /// <item><c>dwFlags: 0</c> -> <b>FILE_NAME_NORMALIZED / VOLUME_NAME_DOS</b> - Return the normalized drive name with the drive letter. </item>
    /// <item><c>dwFlags: 1</c> -> <b>VOLUME_NAME_GUID</b> - Return the path with a volume GUID path instead of the drive name. </item>
    /// <item><c>dwFlags: 4</c> -> <b>VOLUME_NAME_NONE</b> - Return the NT device object path. </item>
    /// <item><c>dwFlags: 8</c> -> <b>FILE_NAME_OPENED</b> - Return the opened file name (not normalized). </item>
    /// </list>
    /// </param>
    /// <remarks> Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfinalpathnamebyhandlew </remarks>
    /// <returns>If the function succeeds, the return value is the length of the string received by lpszFilePath, in TCHARs. <br/> 
    /// This value does not include the size of the terminating null character.
    /// </returns>
    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true)]
    internal static unsafe partial uint GetFinalPathNameByHandleNativeWindows(
        SafeFileHandle hFile, char* lpszFilePath, uint cchFilePath, uint dwFlags
    );

    
    /// <summary> A native <c>GetLongPathNameW</c> call on Windows X64 machines. </summary>
    /// <param name="lpszShortPath">
    /// The path to be converted. <br/>
    /// By default, the name is limited to MAX_PATH characters. 
    /// To extend this limit to 32,767 wide characters, prepend "\\?\" to the path. 
    /// </param>
    /// <param name="cchBuffer">The size of the buffer <paramref name="lpszLongPath"/> points to, in TCHARs.</param>
    /// <param name="lpszLongPath">
    /// A pointer to the buffer to receive the long path. <br/>
    /// You can use the same buffer you used for the lpszShortPath parameter.
    /// </param>
    /// <remarks>Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getlongpathnamew </remarks>
    /// <returns>
    /// If the function succeeds, the return value is the length, in TCHARs, of the string copied to lpszLongPath, not including the terminating null character. <br/> <br/>
    /// 
    /// If the lpszLongPath buffer is too small to contain the path, the return value is the size, in TCHARs, of the buffer that is required to hold the path and the terminating null character. <br/> <br/>
    ///
    /// If the function fails for any other reason, such as if the file does not exist, the return value is zero. 
    /// To get extended error information, call GetLastError.
    /// </returns>
    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", EntryPoint = "GetLongPathNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static unsafe partial uint GetLongPathNameWNativeWindows(string lpszShortPath, char* lpszLongPath, uint cchBuffer);

    /// <summary>
    /// A native CreateFileW call on Windows 10/11 hosts, used by <see cref="TryOpenHandleNoFollow"/>. <br/>
    /// 
    /// Creates or opens a file or I/O device.
    /// </summary>
    /// <remarks> 
    /// <b>Note:</b> When CreateFile opens an existing file, it generally combines the file flags with the file attributes of the existing file, and ignores any file attributes supplied as part of <paramref name="dwFlagsAndAttributes"/>.
    /// 
    /// Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew 
    /// </remarks>
    /// <returns>
    /// The .NET BCL will create a <see cref="SafeFileHandle"/> using the resulting <c>nint</c> and the field <c>ownsHandle: true</c>
    /// </returns>
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial SafeFileHandle CreateFileWNativeWindows(
        string lpFileName, 
        uint dwDesiredAccess, 
        uint dwShareMode, 
        IntPtr lpSecurityAttributes, 
        uint dwCreationDisposition, 
        uint dwFlagsAndAttributes, 
        IntPtr hTemplateFile
    );

    /// <summary> A native <c>GetFileType</c> call on Windows X64 machines.</summary>
    /// <remarks> <see cref="WindowsFileType"/> is a managed representation of the uint from <c>GetFileType</c> </remarks>
    /// <param name="hFile">A handle to a file or directory.</param>
    /// <returns>A <see cref="WindowsFileType"/> member correlating to the uint from <c>GetFileType</c> </returns>
    [LibraryImport("kernel32.dll", EntryPoint = "GetFileType", SetLastError = true)]
    internal static partial WindowsFileType GetFileTypeNativeWindows(SafeFileHandle hFile);

    /// <summary> A native <c>GetFileType</c> call on Windows X64 machines. </summary>
    /// <param name="hFile">A handle to a file or directory.</param>
    /// <param name="infoClass">Set to <see cref="FileAttributeTagInfoClass"/> </param>
    /// <param name="info">A <see cref="FileAttributeTagInfo"/> struct. </param>
    /// <param name="size">The size of the <see cref="FileAttributeTagInfo"/> struct assigned to <paramref name="info"/> </param>
    /// <returns><c>true</c> if the call was successful, otherwise <c>false</c>.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetFileInformationByHandleExNativeWindows(
        SafeFileHandle hFile, int infoClass, out FileAttributeTagInfo info, uint size
    );

    /// <summary> A native <c>GetFileType</c> call on Windows X64 machines. </summary>
    /// <param name="hFile">A handle to a file or directory.</param>
    /// <param name="infoClass">Set to <see cref="FileIdInfoClass"/> </param>
    /// <param name="info">A <see cref="FileIdInfo"/> struct. </param>
    /// <param name="size">The size of the <see cref="FileIdInfo"/> struct assigned to <paramref name="info"/> </param>
    /// <returns><c>true</c> if the call was successful, otherwise <c>false</c>.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)] 
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetFileInformationByHandleExNativeWindows(
        SafeFileHandle hFile, int infoClass, out FileIdInfo info, uint size
    );

    #endregion
}
