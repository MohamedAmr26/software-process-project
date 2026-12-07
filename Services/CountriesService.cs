using Entities;
using Microsoft.AspNetCore.Http;
using System.Xml;
using Services.Helpers;
using ServiceContracts;
using ServiceContracts.DTO;

namespace Services
{
 public class CountriesService : ICountriesService
 {
  private readonly ContactStore _store;

  public CountriesService(ContactStore store)
  {
   _store = store;
  }

  public Task<CountryResponse> AddCountry(CountryAddRequest? countryAddRequest)
  {
   ArgumentNullException.ThrowIfNull(countryAddRequest);
   if (countryAddRequest.CountryName == null)
   {
    throw new ArgumentException(nameof(countryAddRequest.CountryName));
   }

   var country = countryAddRequest.ToCountry() with { CountryID = Guid.NewGuid() };
   if (!_store.TryAddCountry(country))
   {
    throw new ArgumentException("Given country name already exists");
   }

   return Task.FromResult(country.ToCountryResponse());
  }

  public Task<List<CountryResponse>> GetAllCountries()
  {
   var countries = _store.GetCountries().Select(country => country.ToCountryResponse()).ToList();
   return Task.FromResult(countries);
  }

  public Task<CountryResponse?> GetCountryByCountryID(Guid? countryID)
  {
   var country = countryID.HasValue ? _store.FindCountry(countryID.Value) : null;
   return Task.FromResult(country?.ToCountryResponse());
  }

  public async Task<int> UploadCountriesFromExcelFile(IFormFile formFile)
  {
   using var stream = new MemoryStream();
   await formFile.CopyToAsync(stream);
   stream.Position = 0;
   IReadOnlyList<string>? names;
   try
   {
    names = XlsxWorkbook.ReadFirstColumn(stream, "Countries");
   }
   catch (Exception exception) when (exception is InvalidDataException or XmlException or FormatException or OverflowException)
   {
    throw new InvalidDataException("The file is not a valid .xlsx workbook.", exception);
   }

   if (names is null)
   {
    throw new InvalidDataException("The workbook must contain a sheet named Countries.");
   }

   var countries = names.Select(name => new Country { CountryID = Guid.NewGuid(), CountryName = name });
   return _store.AddCountries(countries);
  }
 }
}
