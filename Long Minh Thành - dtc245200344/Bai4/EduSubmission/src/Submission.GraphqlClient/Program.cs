using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";

using var http = new HttpClient
{
    BaseAddress = new Uri(baseUrl)
};

var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

var dashboardQuery = """
query {
  assignments {
    id
    title
    dueDate
    submissionCount
  }
}
""";

var invalidQuery = """
query {
  assignments {
    id
    score
  }
}
""";

var compactBytes = await SendGraphqlQueryAsync(
    http, "Truy van gon cho danh sach bai tap", compactQuery);
await SendGraphqlQueryAsync(
    http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(
    http, "Truy van loi - truong khong ho tro", invalidQuery);

var restRaw = await http.GetStringAsync("/api/assignments");
var restBytes = Encoding.UTF8.GetByteCount(restRaw);
var savedPercent = restBytes > 0
    ? Math.Round((double)(restBytes - compactBytes) / restBytes * 100, 1)
    : 0;

Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
Console.WriteLine($"GraphQL POST /graphql         : {compactBytes} byte (id, title, isOpen)");
Console.WriteLine($"GraphQL nhe hon REST          : {savedPercent}%");

static async Task<int> SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);

    using var response = await http.PostAsJsonAsync("/graphql", new { query });
    var rawBody = await response.Content.ReadAsStringAsync();
    var byteCount = Encoding.UTF8.GetByteCount(rawBody);

    if (string.IsNullOrWhiteSpace(rawBody))
    {
        Console.WriteLine($"Loi {(int)response.StatusCode}: (Phan hoi rong)");
        Console.WriteLine();
        return byteCount;
    }

    using var doc = JsonDocument.Parse(rawBody);
    var root = doc.RootElement;
    var prettyOptions = new JsonSerializerOptions { WriteIndented = true };

    if (root.TryGetProperty("errors", out var errors) &&
        errors.ValueKind == JsonValueKind.Array &&
        errors.GetArrayLength() > 0)
    {
        var messages = errors.EnumerateArray()
            .Select(e => e.TryGetProperty("message", out var msg) ? msg.GetString() : e.ToString())
            .Where(m => !string.IsNullOrWhiteSpace(m));
        Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", messages)}");
        Console.WriteLine();
        return byteCount;
    }

    if (root.TryGetProperty("data", out var data) &&
        data.ValueKind != JsonValueKind.Null)
    {
        Console.WriteLine(JsonSerializer.Serialize(data, prettyOptions));
    }

    Console.WriteLine();
    return byteCount;
}
