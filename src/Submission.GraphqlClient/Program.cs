using System.Net.Http.Json;
using System.Text.Json;

var baseAddress = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseAddress) };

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
    maxPoints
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

await SendGraphqlQueryAsync(
    http,
    "Truy van gon cho danh sach bai tap",
    compactQuery);

await SendGraphqlQueryAsync(
    http,
    "Truy van cho bang dieu khien giang vien",
    dashboardQuery);

await SendGraphqlQueryAsync(
    http,
    "Truy van loi - truong khong ho tro",
    invalidQuery);

await CompareResponseSizesAsync(http);

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query)
{
    Console.WriteLine(title);

    try
    {
        var response = await http.PostAsJsonAsync(
            "/graphql",
            new GraphqlRequest(query));
        var body = await response.Content
            .ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            var errors = body?.Errors is null
                ? "Khong co noi dung errors."
                : string.Join("; ", body.Errors);
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException exception)
    {
        Console.WriteLine($"Loi mang: {exception.Message}");
    }
}

static async Task CompareResponseSizesAsync(HttpClient http)
{
    var restResponse = await http.GetAsync("/api/assignments");
    var restBytes = await restResponse.Content.ReadAsByteArrayAsync();

    var graphQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";
    var graphResponse = await http.PostAsJsonAsync(
        "/graphql",
        new GraphqlRequest(graphQuery));
    var graphBytes = await graphResponse.Content.ReadAsByteArrayAsync();

    Console.WriteLine();
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine($"REST    GET /api/assignments : {restBytes.Length} byte");
    Console.WriteLine($"GraphQL POST /graphql         : {graphBytes.Length} byte");
}

sealed record GraphqlRequest(string Query);

sealed record GraphqlResponse(
    JsonElement? Data,
    string[]? Errors);
