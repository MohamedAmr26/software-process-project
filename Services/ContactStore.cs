using System.Text.Json;
using Entities;

namespace Services;

public sealed class ContactStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly object _gate = new();
    private readonly string? _peoplePath;
    private readonly string? _countriesPath;
    private Dictionary<Guid, Person> _people = new();
    private Dictionary<Guid, Country> _countries = new();

    public ContactStore()
    {
    }

    public ContactStore(string dataDirectory)
    {
        _peoplePath = Path.Combine(dataDirectory, "persons.json");
        _countriesPath = Path.Combine(dataDirectory, "countries.json");

        _countries = Load<Country>(_countriesPath).ToDictionary(country => country.CountryID);
        _people = Load<Person>(_peoplePath)
            .Select(person => person with
            {
                Country = person.CountryID is Guid id ? _countries.GetValueOrDefault(id) : null
            })
            .ToDictionary(person => person.PersonID);
    }

    internal Person[] GetPeople()
    {
        lock (_gate)
        {
            return _people.Values.ToArray();
        }
    }

    internal Person? FindPerson(Guid id)
    {
        lock (_gate)
        {
            return _people.GetValueOrDefault(id);
        }
    }

    internal void AddPerson(Person person)
    {
        lock (_gate)
        {
            var people = new Dictionary<Guid, Person>(_people);
            people.Add(person.PersonID, person);
            Save(_peoplePath, people.Values);
            _people = people;
        }
    }

    internal bool UpdatePerson(Person person)
    {
        lock (_gate)
        {
            if (!_people.ContainsKey(person.PersonID))
            {
                return false;
            }

            var people = new Dictionary<Guid, Person>(_people) { [person.PersonID] = person };
            Save(_peoplePath, people.Values);
            _people = people;
            return true;
        }
    }

    internal bool RemovePerson(Guid id)
    {
        lock (_gate)
        {
            var people = new Dictionary<Guid, Person>(_people);
            if (!people.Remove(id))
            {
                return false;
            }

            Save(_peoplePath, people.Values);
            _people = people;
            return true;
        }
    }

    internal Country[] GetCountries()
    {
        lock (_gate)
        {
            return _countries.Values.ToArray();
        }
    }

    internal Country? FindCountry(Guid id)
    {
        lock (_gate)
        {
            return _countries.GetValueOrDefault(id);
        }
    }

    internal bool TryAddCountry(Country country)
    {
        return AddCountries([country]) == 1;
    }

    internal int AddCountries(IEnumerable<Country> newCountries)
    {
        lock (_gate)
        {
            var countries = new Dictionary<Guid, Country>(_countries);
            var names = _countries.Values.Select(country => country.CountryName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var country in newCountries)
            {
                if (!names.Contains(country.CountryName) && countries.TryAdd(country.CountryID, country))
                {
                    names.Add(country.CountryName);
                }
            }

            int inserted = countries.Count - _countries.Count;
            if (inserted > 0)
            {
                Save(_countriesPath, countries.Values);
                _countries = countries;
            }

            return inserted;
        }
    }

    private static T[] Load<T>(string path)
    {
        using var file = File.OpenRead(path);
        return JsonSerializer.Deserialize<T[]>(file, JsonOptions)
            ?? throw new InvalidDataException($"Expected a JSON array in '{path}'.");
    }

    private static void Save<T>(string? path, IEnumerable<T> records)
    {
        if (path is null)
        {
            return;
        }

        var temporaryFile = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var file = new FileStream(temporaryFile, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(file, records, JsonOptions);
                file.Flush(flushToDisk: true);
            }

            File.Move(temporaryFile, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile))
            {
                File.Delete(temporaryFile);
            }
        }
    }
}