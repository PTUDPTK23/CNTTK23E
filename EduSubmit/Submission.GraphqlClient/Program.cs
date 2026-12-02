using System.Net.Http.Json;
using System.Text.Json;

var baseAddress = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseAddress) };

var studentQuery = "query { assignments { id title isOpen } }";
var teacherQuery = "query { assignments { id title dueDate submissionCount maxPoints } }";
var invalidQuery = "query { assignments { id score } }";

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", studentQuery);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", teacherQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);
await SendExperimentAsync(http, "4 - truy van rong", "");
await SendExperimentAsync(http, "5 - sai chu hoa", "query { assignments { Title } }");
await SendExperimentAsync(http, "6 - selection long", "query { assignments { title submissions { status } } }");
await SendExperimentAsync(http, "7 - root field/argument sai", "query { assignment(id: 1) { title } }");
await SendMissingContentTypeExperimentAsync(http);
await CompareResponseSizesAsync(http);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();
        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? ["Khong co errors."])}");
            return;
        }
        Console.WriteLine(JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException exception)
    {
        Console.WriteLine($"Loi mang: {exception.Message}");
    }
}

static async Task SendExperimentAsync(HttpClient http, string title, string query)
{
    using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();
    Console.WriteLine($"Pha thu {title}: HTTP {(int)response.StatusCode}; {string.Join("; ", body?.Errors ?? ["data hop le"])}");
}

static async Task SendMissingContentTypeExperimentAsync(HttpClient http)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "/graphql")
    {
        Content = new StringContent("{\"query\":\"query { assignments { id } }\"}")
    };
    using var response = await http.SendAsync(request);
    Console.WriteLine($"Pha thu 8 - khong co Content-Type: HTTP {(int)response.StatusCode}");
}

static async Task CompareResponseSizesAsync(HttpClient http)
{
    using var restResponse = await http.GetAsync("/api/assignments");
    var restBytes = await restResponse.Content.ReadAsByteArrayAsync();
    var query = "query { assignments { id title isOpen } }";
    using var graphResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var graphBytes = await graphResponse.Content.ReadAsByteArrayAsync();
    Console.WriteLine("\nSo sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine($"REST    GET /api/assignments : {restBytes.Length} byte");
    Console.WriteLine($"GraphQL POST /graphql         : {graphBytes.Length} byte");
}

sealed record GraphqlRequest(string Query);
sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
