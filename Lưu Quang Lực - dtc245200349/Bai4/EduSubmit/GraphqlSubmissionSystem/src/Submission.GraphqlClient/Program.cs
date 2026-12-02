using System.Net.Http.Json;
using System.Text.Json;

var url = args.FirstOrDefault(a => a.StartsWith("http", StringComparison.OrdinalIgnoreCase)) ?? "http://localhost:5000";
if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) || (endpoint.Scheme != "http" && endpoint.Scheme != "https"))
{
    Console.Error.WriteLine("URL may chu khong hop le.");
    return 1;
}
using var http = new HttpClient { BaseAddress = endpoint, Timeout = TimeSpan.FromSeconds(10) };
try
{
    await SendQueryAsync(http, "Danh sach sinh vien", "query { assignments { id title isOpen } }");
    await SendQueryAsync(http, "Bang dieu khien giang vien", "query { assignments { id title dueDate submissionCount } }");
    await SendQueryAsync(http, "Truy van loi", "query { assignments { id score } }");
    return 0;
}
catch (HttpRequestException ex)
{
    Console.Error.WriteLine($"Loi ket noi: {ex.Message}");
    return 1;
}
catch (TaskCanceledException)
{
    Console.Error.WriteLine("Qua thoi gian cho may chu.");
    return 1;
}
catch (JsonException ex)
{
    Console.Error.WriteLine($"Phan hoi khong phai JSON hop le: {ex.Message}");
    return 1;
}

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"\n=== {title} ===");
    using var response = await http.PostAsJsonAsync("/graphql", new { query });
    Console.WriteLine($"HTTP {(int)response.StatusCode}");
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();
    if (body is null)
    {
        Console.WriteLine("Phan hoi rong.");
        return;
    }
    if (body.Errors is { Length: > 0 })
        Console.WriteLine("errors: " + string.Join("; ", body.Errors));
    if (!response.IsSuccessStatusCode) return;
    if (body.Data is { ValueKind: not JsonValueKind.Null } data)
        Console.WriteLine(JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
}
public sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
