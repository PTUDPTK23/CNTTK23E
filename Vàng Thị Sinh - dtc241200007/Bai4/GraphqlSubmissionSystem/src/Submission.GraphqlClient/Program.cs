using System.Net.Http.Json;
using System.Text;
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

var invalidQuery = """
query {
  assignments {
    id
    score
  }
}
""";

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "Truy van loi truong khong ho tro", invalidQuery);

// Bước 7: So sánh kích thước phản hồi màn hình danh sách (REST đầy đủ vs GraphQL chọn trường)
var restSimulatedPayload = JsonSerializer.Serialize(new[]
{
    new
    {
        id = 1,
        title = "Bai tap REST API",
        description = "Xay dung API quan ly bai tap va luot nop.",
        dueDate = "2026-03-15",
        isOpen = true,
        submissions = new object[]
        {
            new { studentCode = "SV001", status = "received" },
            new { studentCode = "SV002", status = "graded" }
        }
    },
    new
    {
        id = 2,
        title = "Bai tap SignalR",
        description = "Xay dung hub thong bao trang thai theo thoi gian thuc.",
        dueDate = "2026-03-25",
        isOpen = true,
        submissions = new object[]
        {
            new { studentCode = "SV001", status = "processing" }
        }
    },
    new
    {
        id = 3,
        title = "Bai tap GraphQL",
        description = "Xay dung diem cuoi /graphql cho he thong quan ly nop bai.",
        dueDate = "2026-03-10",
        isOpen = false,
        submissions = Array.Empty<object>()
    }
});

var restBytes = Encoding.UTF8.GetByteCount(restSimulatedPayload);

var gqlCompactResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
var gqlCompactRaw = await gqlCompactResponse.Content.ReadAsStringAsync();
var gqlBytes = Encoding.UTF8.GetByteCount(gqlCompactRaw);

Console.WriteLine("=== So sanh kich thuoc phan hoi cho man hinh danh sach ===");
Console.WriteLine($"REST GET /api/assignments (du moi truong): {restBytes} byte");
Console.WriteLine($"GraphQL POST /graphql (id, title, isOpen): {gqlBytes} byte");
Console.WriteLine();

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"=== {title} ===");
    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode || body?.Errors is { Length: > 0 })
    {
        var errText = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : "Khong co chi tiet loi.";
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errText}");
        Console.WriteLine();
        return;
    }

    var jsonFormatted = JsonSerializer.Serialize(
        body?.Data,
        new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine(jsonFormatted);
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);