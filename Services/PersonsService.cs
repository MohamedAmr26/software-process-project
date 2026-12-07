using System;
using Entities;
using ServiceContracts.DTO;
using ServiceContracts;
using Services.Helpers;
using ServiceContracts.Enums;
using CsvHelper;
using System.Globalization;
using System.IO;
using CsvHelper.Configuration;

namespace Services
{
 public class PersonsService : IPersonsService
 {
  private readonly ContactStore _store;

  public PersonsService(ContactStore store)
  {
   _store = store;
  }

  public Task<PersonResponse> AddPerson(PersonAddRequest? personAddRequest)
  {
   ArgumentNullException.ThrowIfNull(personAddRequest);
   ValidationHelper.ModelValidation(personAddRequest);

   var person = personAddRequest.ToPerson() with
   {
    PersonID = Guid.NewGuid(),
    Country = ResolveCountry(personAddRequest.CountryID)
   };

   _store.AddPerson(person);
   return Task.FromResult(person.ToPersonResponse());
  }

  public Task<List<PersonResponse>> GetAllPersons()
  {
   var people = _store.GetPeople().Select(person => person.ToPersonResponse()).ToList();
   return Task.FromResult(people);
  }

  public Task<PersonResponse?> GetPersonByPersonID(Guid? personID)
  {
   var person = personID.HasValue ? _store.FindPerson(personID.Value) : null;
   return Task.FromResult(person?.ToPersonResponse());
  }

  public async Task<List<PersonResponse>> GetFilteredPersons(string searchBy, string? searchString)
  {
   var people = await GetAllPersons();
   if (string.IsNullOrWhiteSpace(searchString))
   {
    return people;
   }

   var term = searchString.Trim();
   return searchBy switch
   {
    nameof(PersonResponse.PersonName) => people.Where(person => Contains(person.PersonName, term)).ToList(),
    nameof(PersonResponse.Email) => people.Where(person => Contains(person.Email, term)).ToList(),
    nameof(PersonResponse.DateOfBirth) => people.Where(person => Contains(person.DateOfBirth?.ToString("dd MMMM yyyy"), term)).ToList(),
    nameof(PersonResponse.Gender) => people.Where(person => string.Equals(person.Gender, term, StringComparison.OrdinalIgnoreCase)).ToList(),
    nameof(PersonResponse.CountryID) => people.Where(person => Contains(person.Country, term)).ToList(),
    nameof(PersonResponse.Address) => people.Where(person => Contains(person.Address, term)).ToList(),
    _ => people
   };
  }

  private static bool Contains(string? value, string term)
  {
   return value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
  }

  public Task<List<PersonResponse>> GetSortedPersons(List<PersonResponse> allPersons, string sortBy, SortOrderOptions sortOrder)
  {
   if (string.IsNullOrEmpty(sortBy))
    return Task.FromResult(allPersons);

   List<PersonResponse> sortedPersons = (sortBy, sortOrder) switch
   {
    (nameof(PersonResponse.PersonName), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.PersonName, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.PersonName), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.PersonName, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Email), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.Email, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Email), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.Email, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.DateOfBirth), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.DateOfBirth).ToList(),

    (nameof(PersonResponse.DateOfBirth), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.DateOfBirth).ToList(),

    (nameof(PersonResponse.Age), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.Age).ToList(),

    (nameof(PersonResponse.Age), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.Age).ToList(),

    (nameof(PersonResponse.Gender), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.Gender, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Gender), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.Gender, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Country), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.Country, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Country), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.Country, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Address), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.Address, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.Address), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.Address, StringComparer.OrdinalIgnoreCase).ToList(),

    (nameof(PersonResponse.ReceiveNewsLetters), SortOrderOptions.ASC) => allPersons.OrderBy(temp => temp.ReceiveNewsLetters).ToList(),

    (nameof(PersonResponse.ReceiveNewsLetters), SortOrderOptions.DESC) => allPersons.OrderByDescending(temp => temp.ReceiveNewsLetters).ToList(),

    _ => allPersons
   };

   return Task.FromResult(sortedPersons);
  }


  public Task<PersonResponse> UpdatePerson(PersonUpdateRequest? personUpdateRequest)
  {
   ArgumentNullException.ThrowIfNull(personUpdateRequest);
   ValidationHelper.ModelValidation(personUpdateRequest);

   var person = personUpdateRequest.ToPerson() with
   {
    Country = ResolveCountry(personUpdateRequest.CountryID)
   };

   if (!_store.UpdatePerson(person))
   {
    throw new ArgumentException("Given person id doesn't exist");
   }

   return Task.FromResult(person.ToPersonResponse());
  }

  public Task<bool> DeletePerson(Guid? personID)
  {
   if (!personID.HasValue)
   {
    throw new ArgumentNullException(nameof(personID));
   }

   return Task.FromResult(_store.RemovePerson(personID.Value));
  }

  private Country? ResolveCountry(Guid? countryID)
  {
   if (!countryID.HasValue)
   {
    return null;
   }

   return _store.FindCountry(countryID.Value) ?? throw new ArgumentException("Given country id doesn't exist");
  }

  public async Task<MemoryStream> GetPersonsCSV()
  {
   MemoryStream memoryStream = new MemoryStream();
   StreamWriter streamWriter = new StreamWriter(memoryStream);

   CsvConfiguration csvConfiguration = new CsvConfiguration(CultureInfo.InvariantCulture);
   CsvWriter csvWriter = new CsvWriter(streamWriter, csvConfiguration);

   csvWriter.WriteField(nameof(PersonResponse.PersonName));
   csvWriter.WriteField(nameof(PersonResponse.Email));
   csvWriter.WriteField(nameof(PersonResponse.DateOfBirth));
   csvWriter.WriteField(nameof(PersonResponse.Age));
   csvWriter.WriteField(nameof(PersonResponse.Gender));
   csvWriter.WriteField(nameof(PersonResponse.Country));
   csvWriter.WriteField(nameof(PersonResponse.Address));
   csvWriter.WriteField(nameof(PersonResponse.ReceiveNewsLetters));
   csvWriter.NextRecord();

   List<PersonResponse> persons = await GetAllPersons();

   foreach (PersonResponse person in persons)
   {
    csvWriter.WriteField(person.PersonName);
    csvWriter.WriteField(person.Email);
    if (person.DateOfBirth.HasValue)
     csvWriter.WriteField(person.DateOfBirth.Value.ToString("yyyy-MM-dd"));
    else
     csvWriter.WriteField("");
    csvWriter.WriteField(person.Age);
    csvWriter.WriteField(person.Gender);
    csvWriter.WriteField(person.Country);
    csvWriter.WriteField(person.Address);
    csvWriter.WriteField(person.ReceiveNewsLetters);
    csvWriter.NextRecord();
   }

   csvWriter.Flush();
   memoryStream.Position = 0;
   return memoryStream;
  }

  public async Task<MemoryStream> GetPersonsExcel()
  {
   string[] headers = ["Person Name", "Email", "Date of Birth", "Age", "Gender", "Country", "Address", "Receive News Letters"];
   var people = await GetAllPersons();
   var rows = people.Select(person => new object?[]
   {
    person.PersonName, person.Email, person.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
    person.Age, person.Gender, person.Country, person.Address, person.ReceiveNewsLetters
   });

   return XlsxWorkbook.WriteSheet("PersonsSheet", headers, rows);
  }
 }
}
