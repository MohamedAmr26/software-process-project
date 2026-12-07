namespace Entities;

public sealed record Country
{
    public Guid CountryID { get; init; }
    public string? CountryName { get; init; }
}