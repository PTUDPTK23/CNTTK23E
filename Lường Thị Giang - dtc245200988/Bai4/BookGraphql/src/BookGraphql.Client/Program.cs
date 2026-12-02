// Bai 4 - Buoc 8: Client gui truy van GraphQL bang HttpClient va doc JsonElement
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = "http://localhost:5200";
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
        price
      }
    }
    """;

await SendQueryAsync(http, "1. Compact Query (200 OK)", compactQuery);
await SendQueryAsync(http, "2. Full Query (200 OK)", fullQuery);
await SendQueryAsync(http, "3. Invalid Query - price (400 Bad Request)", invalidQuery);

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"=== {title} ===");
    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? [])}");
        Console.WriteLine();
        return;
    }

    var json = JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine(json);
    Console.WriteLine();
}

record GraphqlRequest(string query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);