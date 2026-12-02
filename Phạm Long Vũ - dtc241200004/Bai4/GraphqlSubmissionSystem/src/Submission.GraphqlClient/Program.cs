using System.Net.Http.Json;
using System.Text.Json;

var apiBaseUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(apiBaseUrl) };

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

var maxPointsQuery = """
query {
  assignments {
    id
    title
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

try
{
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
    await SendGraphqlQueryAsync(http, "BT1 - Truy van kem truong maxPoints", maxPointsQuery);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Loi ket noi den may chu ({apiBaseUrl}): {ex.Message}");
}

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errorMessage = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : response.ReasonPhrase;
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMessage}");
        Console.WriteLine();
        return;
    }

    var options = new JsonSerializerOptions { WriteIndented = true };
    Console.WriteLine(JsonSerializer.Serialize(body?.Data, options));
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
