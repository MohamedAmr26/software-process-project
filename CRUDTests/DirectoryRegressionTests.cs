using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Entities;
using ServiceContracts.DTO;
using ServiceContracts.Enums;
using Services;
using Xunit;

namespace CRUDTests;

public class DirectoryRegressionTests
{
    [Fact]
    public async Task GenderSearchMatchesTheSelectedCategory()
    {
        var store = new ContactStore();
        var country = await new CountriesService(store).AddCountry(new CountryAddRequest { CountryName = "Egypt" });
        var people = new PersonsService(store);
        await people.AddPerson(CreateRequest("Reem", "reem@example.com", country.CountryID, GenderOptions.Female));
        await people.AddPerson(CreateRequest("Omar", "omar@example.com", country.CountryID, GenderOptions.Male));

        var result = await people.GetFilteredPersons(nameof(PersonResponse.Gender), "  male ");

        Assert.Equal("Omar", Assert.Single(result).PersonName);
        Assert.Empty(await people.GetFilteredPersons(nameof(PersonResponse.Address), "Cairo"));
    }

    [Fact]
    public void AgeCountsCompletedYears()
    {
        var birthdayAhead = DateTime.Today.AddYears(-25).AddDays(2);
        var person = new Person { DateOfBirth = birthdayAhead };

        Assert.Equal(24d, person.ToPersonResponse().Age);
        Assert.Null((person with { DateOfBirth = DateTime.Today.AddDays(1) }).ToPersonResponse().Age);
    }

    [Fact]
    public async Task ConcurrentEditsPersistAcrossStoreReopen()
    {
        var directory = Directory.CreateTempSubdirectory("directory-tests-");
        var peoplePath = Path.Combine(directory.FullName, "persons.json");
        var countriesPath = Path.Combine(directory.FullName, "countries.json");

        try
        {
            File.WriteAllText(peoplePath, "[]");
            File.WriteAllText(countriesPath, "[]");
            var store = new ContactStore(directory.FullName);
            var country = await new CountriesService(store).AddCountry(new CountryAddRequest { CountryName = "Egypt" });
            var service = new PersonsService(store);
            var additions = Enumerable.Range(1, 8).Select(number => Task.Run(() =>
                service.AddPerson(CreateRequest($"Person {number}", $"test{number}@example.com", country.CountryID, GenderOptions.Other))));
            var added = await Task.WhenAll(additions);
            var update = added[0].ToPersonUpdateRequest();
            update.PersonName = "Updated Person";
            await service.UpdatePerson(update);
            Assert.True(await service.DeletePerson(added[1].PersonID));

            var reopened = new PersonsService(new ContactStore(directory.FullName));
            var saved = await reopened.GetAllPersons();

            Assert.Equal(7, saved.Count);
            Assert.Contains(saved, person => person.PersonID == added[0].PersonID && person.PersonName == "Updated Person" && person.Country == "Egypt");
            Assert.DoesNotContain(saved, person => person.PersonID == added[1].PersonID);
        }
        finally
        {
            File.Delete(peoplePath);
            File.Delete(countriesPath);
            directory.Delete();
        }
    }

    private static PersonAddRequest CreateRequest(string name, string email, Guid countryID, GenderOptions gender)
    {
        return new PersonAddRequest { PersonName = name, Email = email, CountryID = countryID, Gender = gender };
    }
}