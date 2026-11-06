namespace Api.Common;

/// <summary>Version 7 GUIDs with bytes 0–5 and 10–15 swapped, so SQL Server (bytes 10–15 compared first) sorts
/// them by creation time. Only SQL Server does; don't decode them as v7.</summary>
public static class SqlServerGuid
{
    public static Guid NewGuid(DateTimeOffset timestamp)
    {
        // RFC 9562 byte order: the timestamp is in bytes 0–5.
        Span<byte> bytes = stackalloc byte[16];
        Guid.CreateVersion7(timestamp).TryWriteBytes(bytes, bigEndian: true, out _);

        Span<byte> time = stackalloc byte[6];
        bytes[..6].CopyTo(time);
        bytes[10..].CopyTo(bytes[..6]);
        time.CopyTo(bytes[10..]);

        // Bytes 8–15 are the same in either byte order, so the timestamp stays where SQL Server compares first.
        return new Guid(bytes, bigEndian: true);
    }
}
