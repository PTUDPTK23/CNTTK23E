using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.SignalR.Client;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

const string apiBaseUrl = "http://localhost:5000";
var httpClient = new HttpClient { BaseAddress = new Uri(apiBaseUrl) };
await using var connection = new HubConnectionBuilder()
    .WithUrl($"{apiBaseUrl}/hubs/courses")
    .WithAutomaticReconnect()
    .Build();

connection.On<CourseItem>("CourseCreated", course =>
    Console.WriteLine($"\n[NEW] {course.Id} - {course.Name}"));
connection.On<CourseItem>("CourseUpdated", course =>
    Console.WriteLine($"\n[UPDATED] {course.Id} - {(course.IsCompleted ? "đã kết thúc" : "chưa kết thúc")}"));

try
{
    await connection.StartAsync();
    Console.WriteLine("Đã kết nối SignalR. Nhập tên khóa học để tạo; gõ /quit để thoát.");
    Console.WriteLine("Để cập nhật trạng thái, dùng lệnh /complete <id> <true|false>.");

    while (true)
    {
        Console.Write("Tên hoặc lệnh: ");
        var input = Console.ReadLine();
        if (input is null || input.Equals("/quit", StringComparison.OrdinalIgnoreCase))
            break;

        if (input.StartsWith("/complete ", StringComparison.OrdinalIgnoreCase))
        {
            await UpdateCourseAsync(httpClient, input[10..].Trim());
            continue;
        }

        try
        {
            using var response = await httpClient.PostAsJsonAsync("/api/courses", new CreateCourseRequest(input));
            var body = await response.Content.ReadAsStringAsync();
            if (response.IsSuccessStatusCode)
            {
                var course = System.Text.Json.JsonSerializer.Deserialize<CourseItem>(body,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                Console.WriteLine($"Tạo thành công: khóa học #{course?.Id} - {course?.Name}");
            }
            else
            {
                Console.WriteLine($"Máy chủ trả về {(int)response.StatusCode} {response.StatusCode}: {body}");
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"Không thể gọi API: {ex.Message}");
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Không thể kết nối SignalR: {ex.Message}");
}

static async Task UpdateCourseAsync(HttpClient httpClient, string arguments)
{
    var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length != 2 || !int.TryParse(parts[0], out var id) || !bool.TryParse(parts[1], out var isCompleted))
    {
        Console.WriteLine("Cú pháp: /complete <id> <true|false>");
        return;
    }

    try
    {
        using var response = await httpClient.PutAsJsonAsync($"/api/courses/{id}", new UpdateCourseRequest(isCompleted));
        var body = await response.Content.ReadAsStringAsync();
        Console.WriteLine(response.IsSuccessStatusCode
            ? $"Cập nhật thành công: {body}"
            : $"Máy chủ trả về {(int)response.StatusCode} {response.StatusCode}: {body}");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Không thể gọi API: {ex.Message}");
    }
}

public sealed record CreateCourseRequest(string Name);
public sealed record UpdateCourseRequest(bool IsCompleted);
public sealed record CourseItem(int Id, string Name, bool IsCompleted);
