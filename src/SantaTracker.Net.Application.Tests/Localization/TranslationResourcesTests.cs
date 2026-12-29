using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using Moq;
using SantaTracker.Net.Application.Features;
using SantaTracker.Net.Contracts.Constants;
using SantaTracker.Net.Contracts.Dtos;
using SantaTracker.Net.Contracts.Enums;
using Shouldly;

namespace SantaTracker.Net.Application.Tests.Localization;

public class TranslationResourcesTests
{
    private static readonly string[] ExpectedKeys =
    [
        "SantaAtNorthPole",
        "SantaAtNorthPoleDaysUntilChristmas",
        "SantaHaFinishedDeliveringPresents",
        "SantaIsDeliveringPresentsIn",
        "SantaInFlightBetweenCities"
    ];

    [Theory]
    [InlineData("en-US")]
    [InlineData("es-ES")]
    [InlineData("de")]
    [InlineData("ko")]
    [InlineData("nl")]
    public void SupportedCulturesIncludesExpectedLanguagesAndMatchingResourceFiles(string cultureCode)
    {
        SupportedCultures.Cultures.ShouldContain(cultureCode);
        SupportedCultures.CulturesHashSet.ShouldContain(new CultureInfo(cultureCode));

        var translations = LoadTranslations(cultureCode);

        translations.Keys.Order().ToArray().ShouldBe(ExpectedKeys.Order().ToArray());
        foreach (var key in ExpectedKeys)
        {
            translations[key].ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Theory]
    [InlineData("de")]
    [InlineData("ko")]
    [InlineData("nl")]
    public async Task GetSantaLocationHandlerFormatsTranslatedStatusAndLocationMessages(string cultureCode)
    {
        var translations = LoadTranslations(cultureCode);
        var localizer = CreateDictionaryLocalizer(translations, new CultureInfo(cultureCode));
        var routeStart = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        var london = CreateDestination("London", "United Kingdom", routeStart, routeStart.AddHours(1), 51.5074, -0.1278);
        var paris = CreateDestination("Paris", "France", routeStart.AddHours(3), routeStart.AddHours(4), 48.8566, 2.3522);
        var rome = CreateDestination("Rome", "Italy", routeStart.AddHours(6), routeStart.AddHours(7), 41.9028, 12.4964);

        var providerMock = new Mock<ITrackingDataProvider>();
        providerMock
            .Setup(provider => provider.GetSantaRouteDataAsync())
            .ReturnsAsync(new SantaRouteDto
            {
                DepartureAtUtc = new DateTime(2026, 12, 24, 6, 30, 0, DateTimeKind.Utc),
                Destinations = [london, paris, rome]
            });

        var sut = new GetSantaLocationHandler(providerMock.Object, localizer);

        var northPole = await sut.GeAsync(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));
        northPole.Status.ShouldBe(SantaStatus.NorthPole.ToString());
        northPole.Description.ShouldBe(translations["SantaAtNorthPole"]);

        var countdown = await sut.GeAsync(new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc));
        countdown.Status.ShouldBe(SantaStatus.NorthPole.ToString());
        countdown.Description.ShouldContain("5");
        countdown.Description.ShouldBe(string.Format(new CultureInfo(cultureCode), translations["SantaAtNorthPoleDaysUntilChristmas"], 5));

        var delivering = await sut.GeAsync(routeStart);
        delivering.Status.ShouldBe(SantaStatus.InFlight.ToString());
        delivering.Description.ShouldContain("London");
        delivering.Description.ShouldContain("United Kingdom");
        delivering.Description.ShouldBe(string.Format(new CultureInfo(cultureCode), translations["SantaIsDeliveringPresentsIn"], "London", "United Kingdom"));

        var inFlight = await sut.GeAsync(routeStart.AddHours(2));
        inFlight.Status.ShouldBe(SantaStatus.InFlight.ToString());
        inFlight.Description.ShouldContain("London");
        inFlight.Description.ShouldContain("United Kingdom");
        inFlight.Description.ShouldContain("Paris");
        inFlight.Description.ShouldBe(string.Format(new CultureInfo(cultureCode), translations["SantaInFlightBetweenCities"], "London", "United Kingdom", "Paris"));

        var delivered = await sut.GeAsync(routeStart.AddHours(5));
        delivered.Status.ShouldBe(SantaStatus.Delivered.ToString());
        delivered.Description.ShouldBe(translations["SantaHaFinishedDeliveringPresents"]);
    }

    private static Dictionary<string, string> LoadTranslations(string cultureCode)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "Localizations", $"response.{cultureCode}.json");
            if (File.Exists(candidate))
            {
                var json = File.ReadAllText(candidate);
                return JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                    ?? throw new InvalidOperationException($"Translation file '{candidate}' deserialized to null.");
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate 'Localizations/response.{cultureCode}.json' from '{AppContext.BaseDirectory}'.");
    }

    private static IStringLocalizer CreateDictionaryLocalizer(
        IReadOnlyDictionary<string, string> translations,
        CultureInfo culture)
    {
        var localizerMock = new Mock<IStringLocalizer>();
        localizerMock
            .Setup(localizer => localizer[It.IsAny<string>()])
            .Returns((string key) => translations.TryGetValue(key, out var template)
                ? new LocalizedString(key, template, resourceNotFound: false)
                : new LocalizedString(key, key, resourceNotFound: true));

        localizerMock
            .Setup(localizer => localizer[It.IsAny<string>(), It.IsAny<object[]>()])
            .Returns((string key, object[] arguments) => translations.TryGetValue(key, out var template)
                ? new LocalizedString(key, string.Format(culture, template, arguments), resourceNotFound: false)
                : new LocalizedString(key, key, resourceNotFound: true));

        return localizerMock.Object;
    }

    private static SantaDestinationDto CreateDestination(
        string city,
        string region,
        DateTime arrivalUtc,
        DateTime departureUtc,
        double latitude,
        double longitude) => new()
        {
            City = city,
            Region = region,
            Arrival = new DateTimeOffset(arrivalUtc).ToUnixTimeMilliseconds(),
            ArrivalUtc = arrivalUtc,
            Departure = new DateTimeOffset(departureUtc).ToUnixTimeMilliseconds(),
            DepartureUtc = departureUtc,
            Location = new SantaLocationDto { Lat = latitude, Lng = longitude }
        };
}
