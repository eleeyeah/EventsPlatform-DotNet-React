using System.Net.Http.Json;
using Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using Xunit;

namespace EventsPlatform.Tests;

/// <summary>GET /api/events returns events ordered by Date, then Id.</summary>
public class EventsOrderingTests : IClassFixture<EventsPlatformFactory>
{
    private readonly EventsPlatformFactory _factory;
    private readonly HttpClient _client;

    public EventsOrderingTests(EventsPlatformFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static Event NewEvent(string id, DateTime date) => new()
    {
        Id = id,
        Title = "Order " + id,
        Date = date,
        City = "London",
        Venue = "Test venue",
    };

    [Fact]
    public async Task Events_are_returned_by_date_then_id()
    {
        List<DateTime> seededDates;
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            seededDates = await context.Events.Select(e => e.Date).OrderBy(d => d).ToListAsync();
        }

        var earliest = seededDates.First();
        var latest = seededDates.Last();
        var between = seededDates[3].AddDays(1);
        var tieDate = seededDates[5].AddDays(1);

        // Inserted deliberately out of date order, and the tied events in reverse id order.
        var inserted = new List<Event>
        {
            NewEvent("late", latest.AddDays(10)),
            NewEvent("b-tie", tieDate),
            NewEvent("early", earliest.AddDays(-10)),
            NewEvent("a-tie", tieDate),
            NewEvent("mid", between),
        };

        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.Events.AddRange(inserted);
            await context.SaveChangesAsync();
        }

        var events = await _client.GetFromJsonAsync<List<Event>>("/api/events");

        Assert.NotNull(events);
        Assert.Equal(seededDates.Count + inserted.Count, events!.Count);
        foreach (var e in inserted)
            Assert.Contains(events, x => x.Id == e.Id);

        var expected = events.OrderBy(e => e.Date).ThenBy(e => e.Id, StringComparer.Ordinal).Select(e => e.Id).ToList();
        Assert.Equal(expected, events.Select(e => e.Id).ToList());

        var ids = events.Select(e => e.Id).ToList();
        Assert.True(ids.IndexOf("a-tie") < ids.IndexOf("b-tie"));
        Assert.Equal("early", ids.First());
        Assert.Equal("late", ids.Last());
    }
}
