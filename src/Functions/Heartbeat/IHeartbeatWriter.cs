namespace Heartbeat;

public interface IHeartbeatWriter
{
    /// <summary>Inserts a row into <c>dbo.Heartbeat</c>; returns its Id.</summary>
    Task<Guid> WriteAsync(CancellationToken cancellationToken);
}
