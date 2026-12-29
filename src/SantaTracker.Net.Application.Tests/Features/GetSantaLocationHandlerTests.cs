using Microsoft.Extensions.Localization;
using Moq;
using SantaTracker.Net.Application.Features;
using SantaTracker.Net.Contracts.Dtos;
using SantaTracker.Net.Contracts.Enums;
using Shouldly;

namespace SantaTracker.Net.Application.Tests.Features;

public class GetSantaLocationHandlerTests
{
    private static readonly DateTime RouteStart = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime DepartureAt = new(2026, 12, 24, 6, 30, 0, DateTimeKind.Utc);
    private readonly GetSantaLocationHandler _sut;
    private readonly Mock<ITrackingDataProvider> _trackingDataProviderMock = new();
    private readonly Mock<IStringLocalizer> _stringLocalizerMock = new();

    public GetSantaLocationHandlerTests()
    {
        _sut = new(_trackingDataProviderMock.Object, _stringLocalizerMock.Object);
        ConfigureLocalizer();
    }

    [Fact]
    public async Task GeAsyncWhenRouteIsEmptyReturnsNorthPoleDescription()
    {
        // Arrange
        ArrangeRoute();

        // Act
        var response = await _sut.GeAsync(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));

        // Assert
        response.Status.ShouldBe(SantaStatus.NorthPole.ToString());
        response.Description.ShouldBe("SantaAtNorthPole");
        response.FromCity.ShouldBeEmpty();
        response.ToCity.ShouldBeEmpty();
        response.Country.ShouldBeEmpty();
        _stringLocalizerMock.Verify(localizer => localizer["SantaAtNorthPole"], Times.Once);
    }

    [Theory]
    [InlineData(11, 30, "SantaAtNorthPole")]
    [InlineData(12, 1, "SantaAtNorthPoleDaysUntilChristmas|24")]
    [InlineData(12, 23, "SantaAtNorthPoleDaysUntilChristmas|2")]
    [InlineData(12, 24, "SantaAtNorthPole")]
    public async Task NorthPoleDescriptionIncludesChristmasCountdownBeforeChristmasEve(int month, int day, string expected)
    {
        ArrangeRoute(CreateRoute());
        var response = await _sut.GeAsync(new DateTime(2026, month, day, 0, 0, 0, DateTimeKind.Utc));
        response.Description.ShouldBe(expected);
    }

    [Fact]
    public async Task GeAsyncWhenSantaHasNotStartedReturnsNorthPoleDescription()
    {
        // Arrange
        ArrangeRoute(CreateRoute());

        // Act
        var response = await _sut.GeAsync(RouteStart.AddHours(-1));

        // Assert
        response.Status.ShouldBe(SantaStatus.NorthPole.ToString());
        response.Description.ShouldBe("SantaAtNorthPole");
        response.FromCity.ShouldBeEmpty();
        response.ToCity.ShouldBeEmpty();
    }

    [Fact]
    public async Task GeAsyncWhenSantaHasFinishedReturnsDeliveredDescription()
    {
        // Arrange
        ArrangeRoute(CreateRoute());

        // Act
        var response = await _sut.GeAsync(RouteStart.AddHours(2));

        // Assert
        response.Status.ShouldBe(SantaStatus.Delivered.ToString());
        response.Description.ShouldBe("SantaHaFinishedDeliveringPresents");
        _stringLocalizerMock.Verify(localizer => localizer["SantaHaFinishedDeliveringPresents"], Times.Once);
    }

    [Fact]
    public async Task GeAsyncWhenSantaArrivesAtACityReturnsCityDetailsAndLocalizedDescription()
    {
        // Arrange
        var london = Destination("London", "UK", RouteStart, RouteStart.AddHours(1), 51.5074, -0.1278);
        ArrangeRoute([london, Destination("Paris", "France", RouteStart.AddHours(2), RouteStart.AddHours(3))]);

        // Act
        var response = await _sut.GeAsync(RouteStart);

        // Assert
        response.Status.ShouldBe(SantaStatus.InFlight.ToString());
        response.FromCity.ShouldBe("London");
        response.ToCity.ShouldBeEmpty();
        response.Country.ShouldBe("UK");
        response.Description.ShouldBe("SantaIsDeliveringPresentsIn|London|UK");
        response.Latitude.ShouldBe(51.5074);
        response.Longitude.ShouldBe(-0.1278);
        _stringLocalizerMock.Verify(
            localizer => localizer["SantaIsDeliveringPresentsIn", It.IsAny<object[]>()],
            Times.Once);
    }

    [Fact]
    public async Task GeAsyncWhenSantaIsAtCityDepartureBoundaryIncludesCityDetails()
    {
        // Arrange
        var london = Destination("London", "UK", RouteStart, RouteStart.AddHours(1));
        ArrangeRoute([london, Destination("Paris", "France", RouteStart.AddHours(2), RouteStart.AddHours(3))]);

        // Act
        var response = await _sut.GeAsync(RouteStart.AddHours(1));

        // Assert
        response.FromCity.ShouldBe("London");
        response.Country.ShouldBe("UK");
        response.Description.ShouldBe("SantaIsDeliveringPresentsIn|London|UK");
    }

    [Fact]
    public async Task GeAsyncWhenSantaIsBetweenCitiesReturnsOriginAndDestination()
    {
        // Arrange
        var london = Destination("London", "UK", RouteStart, RouteStart.AddHours(1), 50, -2);
        var paris = Destination("Paris", "France", RouteStart.AddHours(3), RouteStart.AddHours(4), 52, 2);
        ArrangeRoute([london, paris, Destination("Rome", "Italy", RouteStart.AddHours(6), RouteStart.AddHours(7))]);

        // Act
        var response = await _sut.GeAsync(RouteStart.AddHours(2));

        // Assert
        response.Status.ShouldBe(SantaStatus.InFlight.ToString());
        response.FromCity.ShouldBe("London");
        response.ToCity.ShouldBe("Paris");
        response.Country.ShouldBe("UK");
        response.Description.ShouldBe("SantaInFlightBetweenCities|London|UK|Paris");
        response.Latitude.ShouldBe(51);
        response.Longitude.ShouldBe(0);
        _stringLocalizerMock.Verify(
            localizer => localizer["SantaInFlightBetweenCities", It.IsAny<object[]>()],
            Times.Once);
    }

    [Fact]
    public async Task GeAsyncWhenNoCityOrFlightIntervalMatchesFallsBackToNorthPole()
    {
        // Arrange
        var route = new List<SantaDestinationDto>
        {
            Destination("London", "UK", RouteStart, RouteStart.AddHours(1)),
            Destination("Paris", "France", RouteStart.AddHours(3), RouteStart.AddHours(4)),
            Destination("Rome", "Italy", RouteStart.AddHours(6), RouteStart.AddHours(7))
        };
        foreach (var destination in route)
        {
            destination.ArrivalUtc = RouteStart.AddYears(-1);
            destination.DepartureUtc = RouteStart.AddYears(-1);
        }

        ArrangeRoute(route);

        // Act
        var response = await _sut.GeAsync(RouteStart.AddHours(2));

        // Assert
        response.Status.ShouldBe(SantaStatus.NorthPole.ToString());
        response.Description.ShouldBe("SantaAtNorthPole");
        response.FromCity.ShouldBeEmpty();
        response.ToCity.ShouldBeEmpty();
        response.Country.ShouldBeEmpty();
        _stringLocalizerMock.Verify(localizer => localizer["SantaAtNorthPole"], Times.Once);
    }

    [Fact]
    public void GetSantaStatusWhenScheduleIsFromPreviousYearShiftsScheduleToCurrentYear()
    {
        // Arrange
        var previousYearRoute = new[]
        {
            Destination("London", "UK", RouteStart.AddYears(-1), RouteStart.AddHours(1).AddYears(-1)),
            Destination("Paris", "France", RouteStart.AddHours(2).AddYears(-1), RouteStart.AddHours(3).AddYears(-1))
        };

        // Act & Assert
        GetSantaLocationHandler.GetSantaStatus(RouteStart, previousYearRoute)
            .ShouldBe(SantaStatus.InFlight);
    }

    [Theory]
    [InlineData(2026, 12, 1, 23)]
    [InlineData(2026, 12, 23, 1)]
    [InlineData(2026, 12, 24, 0)]
    [InlineData(2026, 12, 25, 0)]
    public async Task GeAsyncReturnsUtcDepartureAndCalendarDaysUntilDeparture(
        int year, int month, int day, int expectedDaysUntilDeparture)
    {
        // Arrange
        ArrangeRoute(CreateRoute());
        var utcNow = new DateTime(year, month, day, 5, 0, 0, DateTimeKind.Utc);

        // Act
        var response = await _sut.GeAsync(utcNow);

        // Assert
        response.DepartureAtUtc.ShouldBe(DepartureAt);
        response.DaysUntilDeparture.ShouldBe(expectedDaysUntilDeparture);
    }

    [Theory]
    [InlineData(2026, 12, 25, 23, 59, 59, 2026, 0)]
    [InlineData(2026, 12, 26, 0, 0, 0, 2027, 363)]
    [InlineData(2026, 12, 27, 5, 0, 0, 2027, 362)]
    [InlineData(2026, 12, 31, 23, 59, 59, 2027, 358)]
    [InlineData(2027, 1, 1, 0, 0, 0, 2027, 357)]
    [InlineData(2027, 1, 2, 12, 0, 0, 2027, 356)]
    [InlineData(2027, 12, 26, 0, 0, 0, 2028, 364)]
    public async Task GeAsyncRollsNextDepartureForwardFromBoxingDayUtcAndContinuesCountdownAcrossNewYear(
        int year,
        int month,
        int day,
        int hour,
        int minute,
        int second,
        int expectedDepartureYear,
        int expectedDaysUntilDeparture)
    {
        // Arrange
        ArrangeRoute(CreateRoute());
        var utcNow = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
        var expectedDepartureAt = new DateTime(expectedDepartureYear, 12, 24, 6, 30, 0, DateTimeKind.Utc);

        // Act
        var response = await _sut.GeAsync(utcNow);

        // Assert
        response.DepartureAtUtc.ShouldBe(expectedDepartureAt);
        response.DaysUntilDeparture.ShouldBe(expectedDaysUntilDeparture);
    }

    private void ArrangeRoute(List<SantaDestinationDto>? destinations = null)
    {
        _trackingDataProviderMock
            .Setup(provider => provider.GetSantaRouteDataAsync())
            .ReturnsAsync(new SantaRouteDto
            {
                DepartureAtUtc = DepartureAt,
                Destinations = destinations ?? []
            });
    }

    private static List<SantaDestinationDto> CreateRoute() =>
    [
        Destination("London", "UK", RouteStart, RouteStart.AddHours(1)),
        Destination("Paris", "France", RouteStart.AddHours(2), RouteStart.AddHours(3))
    ];

    private static SantaDestinationDto Destination(
        string city,
        string region,
        DateTime arrivalUtc,
        DateTime departureUtc,
        double latitude = 0,
        double longitude = 0) => new()
        {
            City = city,
            Region = region,
            Arrival = new DateTimeOffset(arrivalUtc).ToUnixTimeMilliseconds(),
            ArrivalUtc = arrivalUtc,
            Departure = new DateTimeOffset(departureUtc).ToUnixTimeMilliseconds(),
            DepartureUtc = departureUtc,
            Location = new SantaLocationDto { Lat = latitude, Lng = longitude }
        };

    private void ConfigureLocalizer()
    {
        _stringLocalizerMock
            .Setup(localizer => localizer[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        _stringLocalizerMock
            .Setup(localizer => localizer[It.IsAny<string>(), It.IsAny<object[]>()])
            .Returns((string key, object[] arguments) =>
                new LocalizedString(key, $"{key}|{string.Join('|', arguments)}"));
    }
}
