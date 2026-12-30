using System.Net.Http.Json;
using System.Text.Json;

using var http = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5200")
};

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true
};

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
    title
    price
  }
}
""";

await SendQueryAsync(http, "1. compactQuery (id, title)", compactQuery, jsonOptions);
await SendQueryAsync(http, "2. fullQuery (tat ca truong)", fullQuery, jsonOptions);
await SendQueryAsync(http, "3. invalidQuery (truong price khong hop le)", invalidQuery, jsonOptions);

static async Task SendQueryAsync(
    HttpClient http,
    string title,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine($"=== {title} ===");
    var response = await http.PostAsJsonAsync(
        "/graphql", new GraphqlRequest(query));
    var body = await response.Content
        .ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errors = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : "Khong co chi tiet loi.";
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
        Console.WriteLine();
        return;
    }

    Console.WriteLine(JsonSerializer.Serialize(body?.Data, jsonOptions));
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
