using System.Net.Http.Headers;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
var key = builder.Configuration["INTERNAL_KEY"] ?? throw new InvalidOperationException("Missing INTERNAL_KEY");
builder.Services.AddSignalR(options => options.MaximumReceiveMessageSize = 4096);
builder.Services.AddHttpClient("api", client => {
    client.BaseAddress = new Uri(builder.Configuration["API_URL"] ?? "http://localhost:5000");
    client.Timeout = TimeSpan.FromSeconds(3);
});
var app = builder.Build();
app.MapHub<SubmissionHub>("/hubs/submissions");
app.MapGet("/health", () => Results.Ok(new { service = "dt15-signalr" }));
app.MapPost("/internal/events", async (HttpRequest request, StatusEvent message, IHubContext<SubmissionHub> hubs) => {
    if (request.Headers["X-Internal-Key"] != key) return Results.StatusCode(403);
    if (!Guid.TryParse(message.SubmissionId, out _) || message.Status is not ("COMPLETED" or "ERROR")) return Results.BadRequest();
    await hubs.Clients.Group($"submission:{message.SubmissionId}").SendAsync("SubmissionStatusChanged", message);
    return Results.NoContent();
});
app.Run();

record StatusEvent(string SubmissionId, string Status, DateTimeOffset UpdatedAt);

class SubmissionHub(IHttpClientFactory clients, IConfiguration configuration) : Hub
{
    public async Task WatchSubmission(string id)
    {
        if (!Guid.TryParse(id, out _)) throw new HubException("Invalid submission ID");
        var request = Context.GetHttpContext()!.Request;
        var bearer = request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer)) bearer = $"Bearer {request.Query["access_token"]}";
        using var check = new HttpRequestMessage(HttpMethod.Get, $"/internal/submissions/{id}/access");
        if (!AuthenticationHeaderValue.TryParse(bearer, out var authorization)) throw new HubException("Login required");
        check.Headers.Authorization = authorization;
        check.Headers.Add("X-Internal-Key", configuration["INTERNAL_KEY"]);
        using var response = await clients.CreateClient("api").SendAsync(check, Context.ConnectionAborted);
        if (!response.IsSuccessStatusCode) throw new HubException("Submission unavailable");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{id}");
        await Clients.Caller.SendAsync("WatchConfirmed", new { submissionId = id });
    }

    public Task UnwatchSubmission(string id) => Groups.RemoveFromGroupAsync(Context.ConnectionId, $"submission:{id}");
}
