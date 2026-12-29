using Microsoft.AspNetCore.Mvc;
using Moq;
using SantaTracker.Net.Application.Features;
using SantaTracker.Net.Contracts.Enums;
using SantaTracker.Net.Contracts.Responses;
using SantaTracker.Net.WebApi.Controllers.v1;
using Shouldly;

namespace SantaTracker.Net.WebApi.Tests.Controllers.v1;

public class SantaControllerTests
{
    [Fact]
    public async Task GetSantaLocationAsync_ReturnsOkWithHandlerResponse()
    {
        // Arrange
        var expected = GetSantaLocationResponse.NorthPoleLocation(
            "At North Pole",
            SantaStatus.NorthPole.ToString());

        var handlerMock = new Mock<IGetSantaLocationHandler>(MockBehavior.Strict);
        handlerMock
            .Setup(h => h.GeAsync(null))
            .ReturnsAsync(expected);

        var controller = new SantaController();

        // Act
        var actionResult = await controller.GetSantaLocationAsync("en-US", handlerMock.Object);

        // Assert
        var okResult = actionResult.ShouldBeOfType<OkObjectResult>();
        okResult.StatusCode.ShouldBe(200);
        okResult.Value.ShouldBeSameAs(expected);
        handlerMock.Verify(h => h.GeAsync(null), Times.Once);
    }

    [Fact]
    public async Task GetSantaLocationTestAsync_ForwardsProvidedUtcTimestampToHandler()
    {
        // Arrange
        var testDateTime = new DateTime(2026, 12, 24, 21, 1, 0, DateTimeKind.Utc);
        var expected = new GetSantaLocationResponse
        {
            Status = SantaStatus.InFlight.ToString(),
            Description = "Santa is delivering presents in London, United Kingdom",
            FromCity = "London",
            Country = "United Kingdom",
            Latitude = 51.5074,
            Longitude = -0.1278
        };

        var handlerMock = new Mock<IGetSantaLocationHandler>(MockBehavior.Strict);
        handlerMock
            .Setup(h => h.GeAsync(testDateTime))
            .ReturnsAsync(expected);

        var controller = new SantaController();

        // Act
        var actionResult = await controller.GetSantaLocationTestAsync(
            handlerMock.Object,
            testDateTime,
            "es-ES");

        // Assert
        var okResult = actionResult.ShouldBeOfType<OkObjectResult>();
        okResult.StatusCode.ShouldBe(200);
        okResult.Value.ShouldBeSameAs(expected);
        handlerMock.Verify(h => h.GeAsync(testDateTime), Times.Once);
    }
}
