using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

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

var prettyJson = new JsonSerializerOptions { WriteIndented = true };

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap (sinh vien)", compactQuery, prettyJson);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery, prettyJson);
await SendGraphqlQueryAsync(http, "Truy van BT1 - truong maxPoints", maxPointsQuery, prettyJson);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro (score)", invalidQuery, prettyJson);

await ComparePayloadSizeAsync(http, compactQuery);

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        // Kiem tra ma trang thai va Errors truoc khi doc Data.
        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase ?? "Yeu cau that bai.";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMessage}");
            Console.WriteLine();
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Errors: {string.Join("; ", body.Errors)}");
            Console.WriteLine();
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(body?.Data, jsonOptions));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi may chu ({http.BaseAddress}): {ex.Message}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Loi doc phan hoi JSON: {ex.Message}");
    }

    Console.WriteLine();
}

static async Task ComparePayloadSizeAsync(HttpClient http, string compactQuery)
{
    const int slideRestBaselineBytes = 596;
    const string heading = "So sanh kich thuoc phan hoi cho man hinh danh sach";
    Console.WriteLine(heading);
    Console.WriteLine(new string('-', heading.Length));

    try
    {
        var restBytes = await http.GetByteArrayAsync("/api/assignments");

        using var graphqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        graphqlResponse.EnsureSuccessStatusCode();
        var graphqlBytes = await graphqlResponse.Content.ReadAsByteArrayAsync();

        var savedVsRest = restBytes.Length > 0
            ? (1.0 - (double)graphqlBytes.Length / restBytes.Length) * 100.0
            : 0.0;
        var savedVsBaseline = (1.0 - (double)graphqlBytes.Length / slideRestBaselineBytes) * 100.0;

        Console.WriteLine($"REST    GET  /api/assignments : {restBytes.Length} byte (du moi truong, moc slide: {slideRestBaselineBytes} byte)");
        Console.WriteLine($"GraphQL POST /graphql         : {graphqlBytes.Length} byte (id, title, isOpen)");
        Console.WriteLine($"Nhe hon REST hien tai         : {savedVsRest:F1}% (so voi moc 596 byte: {savedVsBaseline:F1}%)");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the do kich thuoc byte do loi ket noi: {ex.Message}");
    }
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
