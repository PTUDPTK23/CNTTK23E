using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

var compactQuery =
"""
query {
  books {
    id
    title
  }
}
""";

using var http = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5091")
};

await SendQueryAsync(http, compactQuery);
await SendQueryAsync(http, "query { books { price } }");

static async Task SendQueryAsync(HttpClient http, string query)
{
    var response = await http.PostAsJsonAsync(
        "/graphql",
        new GraphQLRequest(query));

    var body = await response.Content.ReadFromJsonAsync<GraphQLResponse>();

    Console.WriteLine($"Status: {(int)response.StatusCode} {response.StatusCode}");

    if (response.IsSuccessStatusCode)
    {
        Console.WriteLine(JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions
        {
            WriteIndented = true
        }));
    }
    else
    {
        Console.WriteLine(JsonSerializer.Serialize(body?.Errors, new JsonSerializerOptions
        {
            WriteIndented = true
        }));
    }
}

public sealed record GraphQLRequest(string Query);

public sealed record GraphQLResponse(JsonElement? Data, List<GraphQLError>? Errors);

public sealed record GraphQLError(
    [property: JsonPropertyName("message")] string Message);
