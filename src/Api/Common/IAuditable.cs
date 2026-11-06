namespace Api.Common;

/// <summary>An entity that records when it was created and last updated; EF Core sets both.</summary>
public interface IAuditable
{
    DateTimeOffset CreatedDate { get; }

    DateTimeOffset UpdatedDate { get; }
}
