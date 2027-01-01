using System.Net;
using System.Net.Http.Json;
using Domain;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using Xunit;

namespace EventsPlatform.Tests;

/// <summary>GET /api/events?category=... filters by category, ignoring case.</summary>
public class EventsCategoryFilterTests : IClassFixture<EventsPlatformFactory>
{
    private readonly EventsPlatformFactory _factory;
    private readonly HttpClient _client;

    public EventsCategoryFilterTests(EventsPlatformFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static Event NewEvent(string id, string? category, DateTime date) => new()
    {
        Id = id,
        Title = "Filter " + id,
        Date = date,
        Category = category,
        City = "London",
        Venue = "Test venue",
    };

    private async Task Insert(params Event[] events)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Events.AddRange(events);
        await context.SaveChangesAsync();
    }

    private async Task<List<Event>> Get(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var events = await response.Content.ReadFromJsonAsync<List<Event>>();
        Assert.NotNull(events);
        return events!;
    }

    [Fact]
    public async Task Filtering_by_music_returns_only_music_events()
    {
        var events = await Get("/api/events?category=music");

        Assert.Contains(events, e => e.Title == "Future Event 2");
        Assert.Contains(events, e => e.Title == "Future Event 6");
        Assert.All(events, e => Assert.Equal("music", e.Category?.ToLowerInvariant()));
    }

    [Fact]
    public async Task The_filter_ignores_case_on_both_sides()
    {
        await Insert(
            NewEvent("case-1", "Jazzy", new DateTime(2040, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            NewEvent("case-2", "JAZZY", new DateTime(2040, 1, 2, 0, 0, 0, DateTimeKind.Utc)),
            NewEvent("case-3", "jazzy", new DateTime(2040, 1, 3, 0, 0, 0, DateTimeKind.Utc)));

        foreach (var q in new[] { "jazzy", "JAZZY", "Jazzy" })
        {
            var events = await Get("/api/events?category=" + q);
            Assert.Equal(new[] { "case-1", "case-2", "case-3" }, events.Select(e => e.Id).ToArray());
        }

        var upperMusic = await Get("/api/events?category=MUSIC");
        var lowerMusic = await Get("/api/events?category=music");
        Assert.Equal(lowerMusic.Select(e => e.Id), upperMusic.Select(e => e.Id));
    }

    [Fact]
    public async Task An_unknown_category_returns_an_empty_list()
    {
        var events = await Get("/api/events?category=nope");

        Assert.Empty(events);
    }

    [Fact]
    public async Task A_missing_or_empty_category_returns_all_events()
    {
        var none = await Get("/api/events");
        var empty = await Get("/api/events?category=");

        Assert.True(none.Count >= 10);
        Assert.Equal(none.Select(e => e.Id), empty.Select(e => e.Id));
        for (var i = 1; i <= 8; i++)
            Assert.Contains(empty, e => e.Title == "Future Event " + i);
    }

    [Fact]
    public async Task An_event_without_a_category_never_matches_the_filter()
    {
        await Insert(NewEvent("no-category", null, new DateTime(2041, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        var music = await Get("/api/events?category=music");
        var unknown = await Get("/api/events?category=nope");

        Assert.DoesNotContain(music, e => e.Id == "no-category");
        Assert.Empty(unknown);
    }

    [Fact]
    public async Task Filtered_events_are_ordered_by_date_then_id()
    {
        var date = new DateTime(2042, 5, 5, 0, 0, 0, DateTimeKind.Utc);
        await Insert(
            NewEvent("order-z", "sortcat", date),
            NewEvent("order-a", "sortcat", date),
            NewEvent("order-m", "SortCat", date),
            NewEvent("order-early", "sortcat", date.AddDays(-1)));

        var events = await Get("/api/events?category=sortcat");

        Assert.Equal(
            new[] { "order-early", "order-a", "order-m", "order-z" },
            events.Select(e => e.Id).ToArray());
    }
}
