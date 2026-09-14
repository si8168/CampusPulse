using CampusPulse.Models;
using CampusPulse.Services;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace CampusPulse.Tests;

public class EventServiceTests
{
    private class MockHttpMessageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new List<Event>())
            });
        }
    }

    [Fact]
    public async Task GetAllEventsAsync_ReturnsEventsList()
    {
        var handler = new MockHttpMessageHandler();
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5007") };
        var eventService = new EventService(httpClient);

        var events = await eventService.GetAllEventsAsync();

        Assert.NotNull(events);
    }
}