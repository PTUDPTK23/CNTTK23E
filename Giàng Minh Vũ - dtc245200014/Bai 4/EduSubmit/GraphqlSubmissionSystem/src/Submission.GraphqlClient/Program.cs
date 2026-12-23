using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault()?.TrimEnd('/') ?? "http://localhost:5000";
using var client = new HttpClient { BaseAddress = new Uri(baseUrl) };

var queries = new[]
{
    ("Truy van 1 - danh sach bai tap", "query { assignments { id title isOpen } }"),
    ("Truy van 2 - thong tin han nop", "query { assignments { id title dueDate submissionCount } }"),
    ("Truy van 3 - truong khong ho tro", "query { assignments { id score } }")
};

foreach (var (name, query) in queries)
    await SendGraphqlQueryAsync(client, name, query);

Console.WriteLine("\n=== So sanh kich thuoc phan hoi ===");
try
{
    using var restResponse = await client.GetAsync("/api/assignments");
    var restBytes = await restResponse.Content.ReadAsByteArrayAsync();
    restResponse.EnsureSuccessStatusCode();

    const string comparisonQuery = "query { assignments { id title isOpen } }";
    using var graphqlResponse = await client.PostAsJsonAsync("/graphql", new { query = comparisonQuery });
    var graphqlBytes = await graphqlResponse.Content.ReadAsByteArrayAsync();
    graphqlResponse.EnsureSuccessStatusCode();

    using var restJson = JsonDocument.Parse(restBytes);
    using var graphqlJson = JsonDocument.Parse(graphqlBytes);
    Console.WriteLine($"REST: {restBytes.Length} byte; {restJson.RootElement.GetArrayLength()} assignments.");
    Console.WriteLine($"GraphQL: {graphqlBytes.Length} byte; {graphqlJson.RootElement.GetProperty("data").GetProperty("assignments").GetArrayLength()} assignments.");
    var reduction = restBytes.Length == 0 ? 0 : (restBytes.Length - graphqlBytes.Length) * 100d / restBytes.Length;
    Console.WriteLine($"Chenh lech dung luong: {reduction:F1}%.");
}
catch (Exception ex) when (ex is HttpRequestException or JsonException)
{
    Console.WriteLine($"Khong the do kich thuoc phan hoi: {ex.Message}");
}

static async Task SendGraphqlQueryAsync(HttpClient client, string name, string query)
{
    Console.WriteLine($"\n=== {name} ===\n{query}");
    try
    {
        using var response = await client.PostAsJsonAsync("/graphql", new { query });
        Console.WriteLine($"HTTP {(int)response.StatusCode} {response.StatusCode}");
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (response.IsSuccessStatusCode && payload.TryGetProperty("data", out var data))
            Console.WriteLine($"Data: {data.GetRawText()}");
        else if (payload.TryGetProperty("errors", out var errors))
            Console.WriteLine($"Errors: {errors.GetRawText()}");
        else
            Console.WriteLine($"Phan hoi: {payload.GetRawText()}");
    }
    catch (Exception ex) when (ex is HttpRequestException or JsonException)
    {
        Console.WriteLine($"Khong doc duoc phan hoi: {ex.Message}");
    }
}
