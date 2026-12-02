using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault()?.TrimEnd('/') ?? "http://localhost:5200";
using var client = new HttpClient { BaseAddress = new Uri(baseUrl) };

var queries = new[]
{
    (Name: "Truy vấn rút gọn", Query: "{ books { id title } }"),
    (Name: "Truy vấn đầy đủ", Query: "{ books { id title author year genre } }"),
    (Name: "Truy vấn lỗi", Query: "{ books { id title price } }")
};

foreach (var (name, query) in queries)
{
    Console.WriteLine($"\n{name}: {query}");
    try
    {
        using var response = await client.PostAsJsonAsync("/graphql", new { query });
        Console.WriteLine($"HTTP {(int)response.StatusCode} {response.StatusCode}");

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (response.IsSuccessStatusCode)
        {
            if (payload.TryGetProperty("data", out var data))
            {
                Console.WriteLine(data.GetRawText());
            }
            else
            {
                Console.WriteLine("Phản hồi thành công không có trường data.");
            }
        }
        else if (payload.TryGetProperty("errors", out var errors))
        {
            Console.WriteLine($"Errors: {errors.GetRawText()}");
        }
        else
        {
            Console.WriteLine($"Lỗi HTTP: {payload.GetRawText()}");
        }
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Không kết nối được API: {ex.Message}");
    }
}
