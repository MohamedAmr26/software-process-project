using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Rotativa.AspNetCore;
using ServiceContracts;
using ServiceContracts.DTO;
using ServiceContracts.Enums;
using System.IO;

namespace CRUDExample.Controllers
{
 [Route("[controller]")]
 public class PersonsController : Controller
 {
  private readonly IPersonsService _personsService;
  private readonly ICountriesService _countriesService;

  public PersonsController(IPersonsService personsService, ICountriesService countriesService)
  {
   _personsService = personsService;
   _countriesService = countriesService;
  }

  [Route("[action]")]
  [Route("/")]
  public async Task<IActionResult> Index(string searchBy, string? searchString, string sortBy = nameof(PersonResponse.PersonName), SortOrderOptions sortOrder = SortOrderOptions.ASC)
  {
   ViewBag.SearchFields = new Dictionary<string, string>()
      {
        { nameof(PersonResponse.PersonName), "Person Name" },
        { nameof(PersonResponse.Email), "Email" },
        { nameof(PersonResponse.DateOfBirth), "Date of Birth" },
        { nameof(PersonResponse.Gender), "Gender" },
        { nameof(PersonResponse.CountryID), "Country" },
        { nameof(PersonResponse.Address), "Address" }
      };


   List<PersonResponse> persons = await _personsService.GetFilteredPersons(searchBy, searchString);
   ViewBag.CurrentSearchBy = searchBy;
   ViewBag.CurrentSearchString = searchString;

   List<PersonResponse> sortedPersons = await _personsService.GetSortedPersons(persons, sortBy, sortOrder);
   ViewBag.CurrentSortBy = sortBy;
   ViewBag.CurrentSortOrder = sortOrder.ToString();

   return View(sortedPersons);
  }


  [HttpGet]
  [Route("[action]")]
  public async Task<IActionResult> Create()
  {
   await PopulateCountries();
   return View();
  }

  [HttpPost]
  [Route("[action]")]
  public async Task<IActionResult> Create(PersonAddRequest personAddRequest)
  {
   await ValidatePersonDetails(personAddRequest.CountryID, personAddRequest.DateOfBirth);
   if (!ModelState.IsValid)
   {
    await PopulateCountries();
    return View(personAddRequest);
   }

   await _personsService.AddPerson(personAddRequest);
   return RedirectToAction(nameof(Index));
  }

  [HttpGet]
  [Route("[action]/{personID}")]
  public async Task<IActionResult> Edit(Guid personID)
  {
   var person = await _personsService.GetPersonByPersonID(personID);
   if (person == null)
   {
    return RedirectToAction(nameof(Index));
   }

   await PopulateCountries();
   return View(person.ToPersonUpdateRequest());
  }

  [HttpPost]
  [Route("[action]/{personID}")]
  public async Task<IActionResult> Edit([FromRoute] Guid personID, PersonUpdateRequest personUpdateRequest)
  {
   if (personID == Guid.Empty || personID != personUpdateRequest.PersonID)
   {
    return BadRequest();
   }

   if (await _personsService.GetPersonByPersonID(personID) == null)
   {
    return RedirectToAction(nameof(Index));
   }

   await ValidatePersonDetails(personUpdateRequest.CountryID, personUpdateRequest.DateOfBirth);
   if (!ModelState.IsValid)
   {
    await PopulateCountries();
    return View(personUpdateRequest);
   }

   await _personsService.UpdatePerson(personUpdateRequest);
   return RedirectToAction(nameof(Index));
  }

  private async Task PopulateCountries()
  {
   var countries = await _countriesService.GetAllCountries();
   ViewBag.Countries = countries.Select(country => new SelectListItem
   {
    Text = country.CountryName,
    Value = country.CountryID.ToString()
   });
  }

  private async Task ValidatePersonDetails(Guid? countryID, DateTime? dateOfBirth)
  {
   if (countryID.HasValue && await _countriesService.GetCountryByCountryID(countryID) == null)
   {
    ModelState.AddModelError(nameof(PersonAddRequest.CountryID), "Select a country from the list.");
   }

   if (dateOfBirth?.Date > DateTime.Today)
   {
    ModelState.AddModelError(nameof(PersonAddRequest.DateOfBirth), "Date of birth cannot be in the future.");
   }
  }

  [HttpGet]
  [Route("[action]/{personID}")]
  public async Task<IActionResult> Delete(Guid? personID)
  {
   PersonResponse? personResponse = await _personsService.GetPersonByPersonID(personID);
   if (personResponse == null)
    return RedirectToAction("Index");

   return View(personResponse);
  }

  [HttpPost]
  [Route("[action]/{personID}")]
  public async Task<IActionResult> Delete([FromRoute] Guid personID, [FromForm(Name = "PersonID")] Guid selectedPersonID)
  {
   if (personID == Guid.Empty || personID != selectedPersonID)
   {
    return BadRequest();
   }

   await _personsService.DeletePerson(personID);
   return RedirectToAction(nameof(Index));
  }

  [Route("PersonsPDF")]
  public async Task<IActionResult> PersonsPDF()
  {
   List<PersonResponse> persons = await _personsService.GetAllPersons();

   return new ViewAsPdf("PersonsPDF", persons, ViewData)
   {
    FileName = "persons.pdf",
    PageMargins = new Rotativa.AspNetCore.Options.Margins() { Top = 20, Right = 20, Bottom = 20, Left = 20 },
    PageOrientation = Rotativa.AspNetCore.Options.Orientation.Landscape
   };
  }


  [Route("PersonsCSV")]
  public async Task<IActionResult> PersonsCSV()
  {
   MemoryStream memoryStream = await _personsService.GetPersonsCSV();
   return File(memoryStream, "text/csv; charset=utf-8", "persons.csv");
  }


  [Route("PersonsExcel")]
  public async Task<IActionResult> PersonsExcel()
  {
   MemoryStream memoryStream = await _personsService.GetPersonsExcel();
   return File(memoryStream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "persons.xlsx");
  }
 }
}
