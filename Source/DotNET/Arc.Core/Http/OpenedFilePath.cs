// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Cratis.Arc.Http;

/// <summary>
/// Reads paths from the operating system with every link along them resolved.
/// </summary>
/// <remarks>
/// The path comes from the open handle rather than from the name used to open it, so it names the file that was
/// actually opened even if a path component was replaced in the meantime.
/// </remarks>
internal static partial class OpenedFilePath
{
    const int ProcessFileDescriptorVnodePathInfo = 2;
    const int VnodeFileDescriptorInfoWithPathSize = 1200;
    const int VnodeFileDescriptorInfoPathOffset = 176;
    const string WindowsExtendedPathPrefix = @"\\?\";
    const string WindowsExtendedUncPathPrefix = @"\\?\UNC\";
    const uint FileReadAttributes = 0x80;
    const uint FileShareAll = 0x7;
    const uint OpenExisting = 3;
    const uint FileFlagBackupSemantics = 0x02000000;

    /// <summary>
    /// Gets the real path of an open file.
    /// </summary>
    /// <param name="handle">The open file.</param>
    /// <returns>The real path, or null if the operating system cannot report it.</returns>
    internal static string? Of(SafeFileHandle handle)
    {
        if (OperatingSystem.IsLinux())
        {
            var descriptor = handle.DangerousGetHandle().ToInt32().ToString(CultureInfo.InvariantCulture);
            return File.ResolveLinkTarget($"/proc/self/fd/{descriptor}", returnFinalTarget: false)?.FullName;
        }

        if (OperatingSystem.IsMacOS())
        {
            return FromProcessFileDescriptor(handle);
        }

        return OperatingSystem.IsWindows() ? FromFinalPathName(handle) : null;
    }

    /// <summary>
    /// Gets the real path of an existing file or directory without opening it for reading.
    /// </summary>
    /// <param name="path">The file or directory.</param>
    /// <returns>The real path, or null if it cannot be resolved.</returns>
    internal static string? OfExistingPath(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            using var handle = CreateFile(path, FileReadAttributes, FileShareAll, 0, OpenExisting, FileFlagBackupSemantics, 0);
            return handle.IsInvalid ? null : FromFinalPathName(handle);
        }

        return OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() ? FromUnixRealPath(path) : null;
    }

    static string? FromUnixRealPath(string path)
    {
        // Passing a null buffer lets realpath allocate enough space for the canonical name.
        var resolved = RealPath(path, 0);
        if (resolved == 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUTF8(resolved);
        }
        finally
        {
            Free(resolved);
        }
    }

    static unsafe string? FromProcessFileDescriptor(SafeFileHandle handle)
    {
        var info = stackalloc byte[VnodeFileDescriptorInfoWithPathSize];
        var length = proc_pidfdinfo(
            Environment.ProcessId,
            handle.DangerousGetHandle().ToInt32(),
            ProcessFileDescriptorVnodePathInfo,
            info,
            VnodeFileDescriptorInfoWithPathSize);
        if (length != VnodeFileDescriptorInfoWithPathSize)
        {
            return null;
        }

        var path = new ReadOnlySpan<byte>(info + VnodeFileDescriptorInfoPathOffset, VnodeFileDescriptorInfoWithPathSize - VnodeFileDescriptorInfoPathOffset);
        var terminator = path.IndexOf((byte)0);
        return terminator > 0 ? Encoding.UTF8.GetString(path[..terminator]) : null;
    }

    static unsafe string? FromFinalPathName(SafeFileHandle handle)
    {
        var buffer = new char[512];

        // A too-small buffer reports the length needed; the path may grow in between, so allow a few attempts.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            uint length;
            fixed (char* characters = buffer)
            {
                length = GetFinalPathNameByHandle(handle, characters, (uint)buffer.Length, 0);
            }

            if (length == 0)
            {
                return null;
            }

            if (length < buffer.Length)
            {
                return WithoutExtendedPrefix(new string(buffer, 0, (int)length));
            }

            buffer = new char[length];
        }

        return null;
    }

    static string WithoutExtendedPrefix(string path)
    {
        if (path.StartsWith(WindowsExtendedUncPathPrefix, StringComparison.Ordinal))
        {
            return @"\\" + path[WindowsExtendedUncPathPrefix.Length..];
        }

        return path.StartsWith(WindowsExtendedPathPrefix, StringComparison.Ordinal) ? path[WindowsExtendedPathPrefix.Length..] : path;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "realpath", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RealPath(string path, nint buffer);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "free")]
    private static partial void Free(nint buffer);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc", EntryPoint = "proc_pidfdinfo")]
    private static unsafe partial int proc_pidfdinfo(int pid, int fd, int flavor, byte* buffer, int bufferSize);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true)]
    private static unsafe partial uint GetFinalPathNameByHandle(SafeFileHandle file, char* buffer, uint bufferLength, uint flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, nint securityAttributes, uint creationDisposition, uint flagsAndAttributes, nint templateFile);
}
