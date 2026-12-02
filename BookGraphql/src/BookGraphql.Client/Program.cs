using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var compactQuery = """
    query {
      books {
        id
        title
      }
    }
    """;

var fullQuery = """
    query {
      books {
        id
        title
        author
        year
        genre
      }
    }
    """;

var invalidQuery = """
    query {
      books {
        id
        price
      }
    }
    """;

await SendQueryAsync(http, "Truy van rut gon (id, title)", compactQuery);
await SendQueryAsync(http, "Truy van day du tat ca truong", fullQuery);
await SendQueryAsync(http, "Truy van loi (truong price khong ho tro)", invalidQuery);

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"=== {title} ===");
    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var rawText = await response.Content.ReadAsStringAsync();

        GraphqlResponse? body = null;
        try
        {
            body = JsonSerializer.Deserialize<GraphqlResponse>(
                rawText,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch
        {
            Console.WriteLine($"Phan hoi tho ({(int)response.StatusCode}): {rawText}");
            Console.WriteLine();
            return;
        }

        if (!response.IsSuccessStatusCode)
        {
            var errMsg = body?.Errors is { Length: > 0 }
                ? string.Join(" | ", body.Errors)
                : rawText;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errMsg}");
            Console.WriteLine();
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Canh bao errors: {string.Join(" | ", body.Errors)}");
        }

        if (body?.Data is { ValueKind: not JsonValueKind.Undefined and not JsonValueKind.Null } dataElem)
        {
            var formatted = JsonSerializer.Serialize(
                dataElem,
                new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(formatted);
        }
        else
        {
            Console.WriteLine("Khong co du lieu data.");
        }
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi mang: {ex.Message}");
    }

    Console.WriteLine();
}

record GraphqlRequest([property: JsonPropertyName("query")] string Query);

record GraphqlResponse(
    [property: JsonPropertyName("data")] JsonElement? Data,
    [property: JsonPropertyName("errors")] string[]? Errors);