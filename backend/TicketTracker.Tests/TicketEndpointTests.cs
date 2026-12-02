using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Models;

namespace TicketTracker.Tests;

public sealed class TicketEndpointTests : IDisposable
{
    private readonly TicketApiFactory _factory = new();
    private readonly HttpClient _client;

    public TicketEndpointTests()
    {
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Create_returns_created_ticket()
    {
        await SignInAsync();

        var response = await _client.PostAsJsonAsync("/tickets", new
        {
            title = "Printer jam",
            description = "Lobby printer is stuck.",
            status = "open",
            priority = "high"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(body);
        Assert.True(body.Id > 0);
        Assert.Equal("Printer jam", body.Title);
        Assert.Equal(TicketStatus.Open, body.Status);
        Assert.Equal(TicketPriority.High, body.Priority);
        Assert.NotEqual(default, body.CreatedAt);
        Assert.Equal(body.CreatedAt, body.UpdatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Create_rejects_invalid_title(string title)
    {
        await SignInAsync();

        var response = await _client.PostAsJsonAsync("/tickets", new
        {
            title,
            status = "open",
            priority = "low"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task List_filters_by_status_and_title()
    {
        await SignInAsync();
        await CreateTicketAsync("Alpha network", "open", "high");
        await CreateTicketAsync("Beta network", "closed", "low");

        var byStatus = await _client.GetFromJsonAsync<TicketListResponse>("/tickets?status=open");
        Assert.NotNull(byStatus);
        Assert.Equal(1, byStatus.TotalCount);
        Assert.Equal("Alpha network", Assert.Single(byStatus.Items).Title);

        var byTitle = await _client.GetFromJsonAsync<TicketListResponse>("/tickets?search=Alpha");
        Assert.NotNull(byTitle);
        Assert.Equal(1, byTitle.TotalCount);
        Assert.Equal("Alpha network", Assert.Single(byTitle.Items).Title);

        var byPriority = await _client.GetFromJsonAsync<TicketListResponse>("/tickets?priority=low");
        Assert.NotNull(byPriority);
        Assert.Equal(1, byPriority.TotalCount);
        Assert.Equal("Beta network", Assert.Single(byPriority.Items).Title);
    }

    [Fact]
    public async Task Update_and_delete_ticket()
    {
        await SignInAsync();
        var created = await CreateTicketAsync("Need a reboot", "open", "medium");

        var update = await _client.PutAsJsonAsync($"/tickets/{created.Id}", new
        {
            title = "Need a reboot",
            description = "Waiting on the user.",
            status = "in_progress",
            priority = "high"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var updated = await update.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(updated);
        Assert.Equal(TicketStatus.InProgress, updated.Status);
        Assert.Equal(TicketPriority.High, updated.Priority);
        Assert.True(updated.UpdatedAt >= updated.CreatedAt);

        var missing = await _client.PutAsJsonAsync("/tickets/999999", new
        {
            title = "Missing",
            status = "closed",
            priority = "low"
        });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);

        var deleted = await _client.DeleteAsync($"/tickets/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var afterDelete = await _client.GetAsync($"/tickets/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Summary_counts_each_status_and_priority()
    {
        await SignInAsync();
        await CreateTicketAsync("Open high", "open", "high");
        await CreateTicketAsync("Closed low", "closed", "low");

        var summary = await _client.GetFromJsonAsync<TicketSummaryResponse>("/tickets/summary");

        Assert.NotNull(summary);
        Assert.Equal(1, summary.ByStatus["open"]);
        Assert.Equal(0, summary.ByStatus["in_progress"]);
        Assert.Equal(1, summary.ByStatus["closed"]);
        Assert.Equal(1, summary.ByPriority["high"]);
        Assert.Equal(0, summary.ByPriority["medium"]);
        Assert.Equal(1, summary.ByPriority["low"]);
    }

    [Fact]
    public async Task Get_missing_ticket_returns_404()
    {
        var response = await _client.GetAsync("/tickets/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Create_without_token_returns_401()
    {
        var response = await _client.PostAsJsonAsync("/tickets", new
        {
            title = "Nope",
            status = "open",
            priority = "low"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task SignInAsync()
    {
        var response = await _client.PostAsJsonAsync("/auth/signup", new
        {
            email = "agent@example.com",
            password = "Password123"
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
    }

    private async Task<TicketResponse> CreateTicketAsync(string title, string status, string priority)
    {
        var response = await _client.PostAsJsonAsync("/tickets", new
        {
            title,
            description = "details",
            status,
            priority
        });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<TicketResponse>();
        return body ?? throw new InvalidOperationException("Create returned an empty body.");
    }
}
