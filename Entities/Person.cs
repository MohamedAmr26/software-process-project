using System.Text.Json.Serialization;

namespace Entities;

public sealed record Person
{
    public Guid PersonID { get; init; }
    public string? PersonName { get; init; }
    public string? Email { get; init; }
    public DateTime? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public Guid? CountryID { get; init; }

    [JsonIgnore]
    public Country? Country { get; init; }

    public string? Address { get; init; }
    public bool ReceiveNewsLetters { get; init; }
}