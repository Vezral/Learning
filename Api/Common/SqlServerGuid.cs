namespace Api.Common;

/// <summary>
/// GUIDs that SQL Server sorts in creation order, for clustered primary keys. SQL Server compares
/// <c>UNIQUEIDENTIFIER</c> by bytes 10–15 first (then 8–9, 6–7, 4–5, 0–3), so <see cref="Guid.CreateVersion7()"/>,
/// whose timestamp is in bytes 0–5, is not chronological there and fragments the index. These are version 7 GUIDs
/// with bytes 0–5 and 10–15 swapped: the Unix time in milliseconds, big-endian, ends up in bytes 10–15 (the last group
/// of the string form). Only SQL Server sorts them by time; elsewhere (other databases, strings,
/// <see cref="Guid.CompareTo(Guid)"/>) they sort randomly. Their version bits still say 7, but the first group is not
/// a timestamp, so don't decode them as v7. Swapping the same bytes again gives back the original v7 GUID.
/// </summary>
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

        // Bytes 8–15 are laid out the same in either byte order, so the timestamp stays in the bytes SQL Server
        // compares first.
        return new Guid(bytes, bigEndian: true);
    }
}
