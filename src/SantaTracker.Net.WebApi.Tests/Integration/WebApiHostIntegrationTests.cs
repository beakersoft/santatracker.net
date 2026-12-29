using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using SantaTracker.Net.Contracts.Enums;
using SantaTracker.Net.Contracts.Responses;
using Shouldly;

namespace SantaTracker.Net.WebApi.Tests.Integration;

public class WebApiHostIntegrationTests
{
    private static string ResolveWebApiContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "SantaTracker.Net.WebApi");
            if (File.Exists(Path.Combine(candidate, "appsettings.json")))
            {
                return candidate;
            }

            var srcCandidate = Path.Combine(dir.FullName, "src", "SantaTracker.Net.WebApi");
            if (File.Exists(Path.Combine(srcCandidate, "appsettings.json")))
            {
                return srcCandidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate SantaTracker.Net.WebApi content root.");
    }

    private static async Task<IHost> StartRealWebApiTestHostAsync(string environmentName = "Development")
    {
        var contentRoot = ResolveWebApiContentRoot();
        var host = Program
            .CreateHostBuilder()
            .UseEnvironment(environmentName)
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder
                    .UseContentRoot(contentRoot)
                    .UseTestServer();
            })
            .Build();

        await host.StartAsync();
        return host;
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task HealthEndpoint_OnRealHostStartupAndMiddlewarePipeline_Returns200Ok(string environmentName)
    {
        using var host = await StartRealWebApiTestHostAsync(environmentName);
        using var client = host.GetTestClient();

        var response = await client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldBe("Healthy");
    }

    [Fact]
    public async Task SantaLocationEndpoints_ResolveMiddlewareAndLocalizationEndToEnd()
    {
        using var host = await StartRealWebApiTestHostAsync();
        using var client = host.GetTestClient();

        var currentResponse = await client.GetAsync("/api/santa");
        currentResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var enPayload = await client.GetFromJsonAsync<GetSantaLocationResponse>(
            "/api/santa/location-test?testDateTime=2026-12-24T21:01:00Z&lang=en-US");
        enPayload.ShouldNotBeNull();
        enPayload.Status.ShouldBe(SantaStatus.InFlight.ToString());
        enPayload.FromCity.ShouldBe("London");

        var esPayload = await client.GetFromJsonAsync<GetSantaLocationResponse>(
            "/api/santa/location-test?testDateTime=2026-12-24T21:01:00Z&lang=es-ES");
        esPayload.ShouldNotBeNull();
        esPayload.Status.ShouldBe(SantaStatus.InFlight.ToString());
        esPayload.FromCity.ShouldBe("London");
        esPayload.Description.ShouldNotBeNullOrWhiteSpace();
        esPayload.Description.ShouldNotBe(enPayload.Description);
    }
}
