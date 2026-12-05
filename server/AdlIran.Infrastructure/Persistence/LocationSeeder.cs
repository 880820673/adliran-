using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Persistence;

/// <summary>
/// استان‌ها و شهرهای ناقص دیتابیس را به‌صورت افزایشی کامل می‌کند.
/// رکوردهای موجود دست‌نخورده می‌مانند و فقط موارد جدید اضافه می‌شوند.
/// </summary>
public static class LocationSeeder
{
    public static void Ensure(AppDbContext db, ILogger logger)
    {
        var provinces = db.Provinces
            .Include(p => p.Cities)
            .ToList();

        var nextProvinceId = provinces.Count == 0 ? 1 : provinces.Max(p => p.Id) + 1;
        var nextCityId = db.Cities.Any() ? db.Cities.Max(c => c.Id) + 1 : 1;
        var addedProvinces = 0;
        var addedCities = 0;

        foreach (var (provinceName, cityNames) in IranLocations.All)
        {
            var province = provinces.FirstOrDefault(p => Normalize(p.Name) == Normalize(provinceName));
            if (province is null)
            {
                province = new Province { Id = nextProvinceId++, Name = provinceName };
                db.Provinces.Add(province);
                provinces.Add(province);
                addedProvinces++;
            }

            var existing = new HashSet<string>(
                province.Cities.Select(c => Normalize(c.Name)),
                StringComparer.Ordinal);

            foreach (var cityName in cityNames)
            {
                var key = Normalize(cityName);
                if (key.Length == 0 || !existing.Add(key))
                {
                    continue;
                }

                var city = new City
                {
                    Id = nextCityId++,
                    Name = cityName,
                    ProvinceId = province.Id
                };

                db.Cities.Add(city);
                province.Cities.Add(city);
                addedCities++;
            }
        }

        if (addedProvinces == 0 && addedCities == 0)
        {
            return;
        }

        db.SaveChanges();
        logger.LogInformation(
            "Locations completed: {Provinces} provinces and {Cities} cities added.",
            addedProvinces,
            addedCities);
    }

    private static string Normalize(string? value) =>
        (value ?? string.Empty)
            .Replace('\u064A', '\u06CC')
            .Replace('\u0649', '\u06CC')
            .Replace('\u0643', '\u06A9')
            .Replace("\u200B", string.Empty)
            .Replace("\u200C", string.Empty)
            .Replace("\u200D", string.Empty)
            .Replace("\uFEFF", string.Empty)
            .Replace(" ", string.Empty)
            .Trim();
}
