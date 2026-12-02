# EduSubmit

Project thực hành xây bộ thực thi GraphQL tối giản cho bài tập và lượt nộp, kèm REST để so sánh kích thước phản hồi.

## 8 bước hoàn thành

1. Tạo solution có project ASP.NET Core API và console client.
2. Khai báo `Assignment` và `Submission`, nạp dữ liệu mẫu.
3. Tạo `POST /graphql` và REST `GET /api/assignments`.
4. Viết `SimpleGraphqlExecutor` và parser cho selection set, alias, đối số.
5. Tạo kết quả theo các trường đã chọn; resolver tính `submissionCount` từ `Submissions`.
6. Kiểm tra trường/đối số, cú pháp và trả mảng `errors` đúng khi query sai.
7. Client gửi 2 query hợp lệ, 1 query lỗi; có chế độ đo byte REST/GraphQL.
8. Thêm `requests.http`, bảng 8 ca thử, README và hướng dẫn chạy.

## Chạy

Terminal 1:

```powershell
cd Bai4/EduSubmit
dotnet build EduSubmit.sln
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2 gửi đủ ba truy vấn trong ảnh (hai hợp lệ, một lỗi):

```powershell
cd Bai4/EduSubmit
dotnet run --project src/Submission.GraphqlClient
```

So sánh byte của danh sách REST với truy vấn GraphQL gọn:

```powershell
cd Bai4/EduSubmit
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000/graphql compare
```

Các truy vấn HTTP và tám ca phá thử nằm trong [requests.http](requests.http) và [BreakIt.md](BreakIt.md).

## API và trường hỗ trợ

- `GET /api/assignments`: REST trả đầy đủ dữ liệu bài tập và lượt nộp.
- `POST /graphql`: GraphQL nhận `{ "query": "..." }`.
- `assignments(isOpen)` với `id`, `title`, `description`, `dueDate`, `isOpen`, `submissionCount`, `submissions`.
- `submissions(status)` với `studentCode`, `status`.
- Bí danh trường được hỗ trợ; `submissionCount` được tính từ danh sách `Submissions`.
- Cú pháp, trường hoặc đối số không được hỗ trợ trả HTTP 400 với mảng `errors`.

Dữ liệu hiện là mẫu trong bộ nhớ. Executor triển khai đúng phần cú pháp dùng trong bài thực hành, không phải máy chủ GraphQL đầy đủ.
