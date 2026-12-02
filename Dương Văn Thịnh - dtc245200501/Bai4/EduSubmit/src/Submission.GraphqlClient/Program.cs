using System.Net.Http.Json;
using System.Text.Json;

var endpoint = args.FirstOrDefault(a => Uri.TryCreate(a, UriKind.Absolute, out _)) ?? "http://localhost:5000/graphql";
using var client = new HttpClient();

if (args.Contains("compare", StringComparer.OrdinalIgnoreCase))
{
    await CompareResponseSizes(client, endpoint);
    return;
}

var queries = new (string Name, string Query)[]
{
    ("Danh sach gon", "query { assignments { id title isOpen } }"),
    ("Bang dieu khien", "query { assignments { id title dueDate submissionCount } }"),
    ("Truy van loi", "query { assignments { id score } }")
};

foreach (var (name, query) in queries)
{
    Console.WriteLine($"--- {name} ---");
    await SendQuery(client, endpoint, query);
}

static async Task SendQuery(HttpClient client, string endpoint, string query)
{
    try
    {
        using var response = await client.PostAsJsonAsync(endpoint, new { query });
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Console.WriteLine($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");

        if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array)
        {
            foreach (var error in errors.EnumerateArray())
                Console.WriteLine($"GraphQL error: {error.GetProperty("message").GetString()}");
            return;
        }

        if (root.TryGetProperty("data", out var data))
            Console.WriteLine(JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException ex)
    {
        Console.Error.WriteLine($"Khong ket noi duoc toi {endpoint}: {ex.Message}");
        Console.Error.WriteLine("Hay chay API truoc: dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000");
    }
}

static async Task CompareResponseSizes(HttpClient client, string endpoint)
{
    try
    {
        var graphUri = new Uri(endpoint);
        var restUri = new Uri(graphUri, "/api/assignments");
        using var restResponse = await client.GetAsync(restUri);
        var restBody = await restResponse.Content.ReadAsByteArrayAsync();
        const string query = "query { assignments { id title isOpen } }";
        using var graphResponse = await client.PostAsJsonAsync(endpoint, new { query });
        var graphBody = await graphResponse.Content.ReadAsByteArrayAsync();
        Console.WriteLine($"REST    GET {restUri}: HTTP {(int)restResponse.StatusCode}, {restBody.Length} bytes");
        Console.WriteLine($"GraphQL POST {endpoint}: HTTP {(int)graphResponse.StatusCode}, {graphBody.Length} bytes");
    }
    catch (HttpRequestException ex)
    {
        Console.Error.WriteLine($"Khong ket noi duoc toi API: {ex.Message}");
        Environment.ExitCode = 1;
    }
}
