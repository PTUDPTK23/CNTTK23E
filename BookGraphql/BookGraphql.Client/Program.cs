using System.Net.Http.Json;
using System.Text.Json;

var baseAddress = args.Length > 0 ? args[0] : "http://localhost:5100";
using var http = new HttpClient { BaseAddress = new Uri(baseAddress) };

var queries = new (string Title, string Query)[]
{
    ("Truy van A - danh sach ngan", "query { books { id title } }"),
    ("Truy van B - sach va tac gia", "query { books { title author } }"),
    ("Truy van C - thong tin thu vien", "query { books { id title author publishedYear price } }")
};

foreach (var (title, query) in queries)
    await SendQueryAsync(http, title, query);

await SendQueryAsync(http, "Pha thu - field khong ton tai", "query { books { id rating } }");

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"\n{title}");
    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();
        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"HTTP {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? ["Khong co errors."])}");
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException exception)
    {
        Console.WriteLine($"Loi ket noi: {exception.Message}");
    }
}

sealed record GraphqlRequest(string Query);
sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
