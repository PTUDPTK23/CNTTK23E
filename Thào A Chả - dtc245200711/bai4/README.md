# CourseBoard

Ứng dụng quản lý khóa học ngắn hạn dùng REST API, SignalR và bộ nhớ trong.

## Chạy ứng dụng

Yêu cầu .NET 10 SDK. Mở hai cửa sổ terminal tại thư mục chứa `CourseBoard.slnx`.

Terminal 1:

```powershell
dotnet run --project .\CourseBoard.Api
```

Terminal 2:

```powershell
dotnet run --project .\CourseBoard.Client
```

API chạy tại `http://localhost:5000`; SignalR hub tại `/hubs/courses`. Trong client, nhập tên khóa học để tạo; nhập `/complete <id> true` hoặc `/complete <id> false` để cập nhật trạng thái; nhập `/quit` để thoát. Các khóa học chỉ tồn tại trong bộ nhớ khi API đang chạy.

## Các route

- `GET /api/courses`
- `GET /api/courses/{id}`
- `POST /api/courses` với JSON `{"name":"Kỹ năng thuyết trình"}`
- `PUT /api/courses/{id}` với JSON `{"isCompleted":true}`
