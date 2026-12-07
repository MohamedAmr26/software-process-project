using System;
using Entities;
using ServiceContracts.Enums;

namespace ServiceContracts.DTO
{
  public class PersonResponse
  {
    public Guid PersonID { get; set; }
    public string? PersonName { get; set; }
    public string? Email { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public Guid? CountryID { get; set; }
    public string? Country { get; set; }
    public string? Address { get; set; }
    public bool ReceiveNewsLetters { get; set; }
    public double? Age { get; set; }

    public override bool Equals(object? obj)
    {
      if (obj == null) return false;

      if (obj.GetType() != typeof(PersonResponse)) return false;

      PersonResponse person = (PersonResponse)obj;
      return PersonID == person.PersonID && PersonName == person.PersonName && Email == person.Email && DateOfBirth == person.DateOfBirth && Gender == person.Gender && CountryID == person.CountryID && Address == person.Address && ReceiveNewsLetters == person.ReceiveNewsLetters;
    }

    public override int GetHashCode()
    {
      return base.GetHashCode();
    }

    public override string ToString()
    {
      return $"Person ID: {PersonID}, Person Name: {PersonName}, Email: {Email}, Date of Birth: {DateOfBirth?.ToString("dd MMM yyyy")}, Gender: {Gender}, Country ID: {CountryID}, Country: {Country}, Address: {Address}, Receive News Letters: {ReceiveNewsLetters}";
    }

    public PersonUpdateRequest ToPersonUpdateRequest()
    {
      GenderOptions? gender = Enum.TryParse<GenderOptions>(Gender, ignoreCase: true, out var parsedGender)
        && Enum.IsDefined(parsedGender) ? parsedGender : null;

      return new PersonUpdateRequest
      {
        PersonID = PersonID,
        PersonName = PersonName,
        Email = Email,
        DateOfBirth = DateOfBirth,
        Gender = gender,
        Address = Address,
        CountryID = CountryID,
        ReceiveNewsLetters = ReceiveNewsLetters
      };
    }
  }


  public static class PersonExtensions
  {
    public static PersonResponse ToPersonResponse(this Person person)
    {
      return new PersonResponse
      {
        PersonID = person.PersonID,
        PersonName = person.PersonName,
        Email = person.Email,
        DateOfBirth = person.DateOfBirth,
        Gender = person.Gender,
        CountryID = person.CountryID,
        Country = person.Country?.CountryName,
        Address = person.Address,
        ReceiveNewsLetters = person.ReceiveNewsLetters,
        Age = GetAge(person.DateOfBirth)
      };
    }
    private static int? GetAge(DateTime? dateOfBirth)
    {
      var today = DateTime.Today;
      if (dateOfBirth is not DateTime birthDate || birthDate.Date > today)
      {
        return null;
      }

      var years = today.Year - birthDate.Year;
      return birthDate.Date.AddYears(years) > today ? years - 1 : years;
    }
  }
}
