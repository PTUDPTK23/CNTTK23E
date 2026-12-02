# Bài 4 — REST và GraphQL với EduSubmit

Dự án .NET 10 minh họa GraphQL cho hai màn hình EduSubmit: danh sách bài tập cho sinh viên và bảng điều khiển cho giảng viên. Dữ liệu mẫu được giữ trong bộ nhớ; không cần gói NuGet bên ngoài.

## Cấu trúc

```text
bai4/
├── GraphqlSubmissionSystem.slnx
├── schema.graphql
├── requests.http
└── src/
    ├── Submission.GraphqlApi/
    │   ├── Program.cs
    │   └── SimpleGraphqlExecutor.cs
    └── Submission.GraphqlClient/
        └── Program.cs
```

## Chạy

Build solution:

```powershell
dotnet build GraphqlSubmissionSystem.slnx
```

Terminal 1 — chạy API tại cổng 5000:

```powershell
dotnet run --project src/Submission.GraphqlApi --launch-profile http
```

Terminal 2 — gửi hai truy vấn màn hình, một truy vấn lỗi, truy vấn `maxPoints` và đo kích thước body:

```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000/
```

Các địa chỉ chính:

- `GET /` — thông tin dịch vụ.
- `GET /api/assignments` — REST đầy đủ, dùng để so sánh kích thước.
- `POST /graphql` — nhận JSON dạng `{"query":"..."}`.

Mở `requests.http` trong VS Code để chạy các request mẫu.

## Thiết kế GraphQL

1. **Trường theo màn hình:** sinh viên cần `id`, `title`, `isOpen`; giảng viên cần `id`, `title`, `dueDate`, `submissionCount`. Bài tập BT1 bổ sung `maxPoints`.
2. **Kiểu và quan hệ:** hợp đồng các trường có thể truy vấn nằm trong [`schema.graphql`](schema.graphql). Mỗi `Assignment` có danh sách `Submission` trong dữ liệu; executor tính `submissionCount` từ danh sách đó.
3. **Điểm vào:** `Query.assignments`, gửi qua `POST /graphql`.
4. **Resolver:** `ShapeAssignment` ánh xạ từng trường. `dueDate` được định dạng `yyyy-MM-dd`; `submissionCount` được tính từ `Submissions.Count`; `maxPoints` đọc từ record.
5. **Lỗi:** query rỗng, dạng query không hỗ trợ hoặc trường không nằm trong hợp đồng trả HTTP 400 cùng `errors`. Query hợp lệ trả HTTP 200 cùng `data`.

### Vì sao dùng `Dictionary` và `JsonElement`?

API tạo mỗi Assignment thành `Dictionary<string, object?>` chỉ với những khóa client đã hỏi. Nhờ vậy JSON gọn không chứa các trường dư như DTO REST cố định. Client đọc phần `data` bằng `JsonElement?`, vì hình dạng phản hồi đổi theo query; một DTO cứng sẽ cần thêm kiểu cho từng hình dạng màn hình.

### Chọn REST hay GraphQL?

Trong EduSubmit, REST vẫn phù hợp cho thao tác tài nguyên cố định, nhận tệp và các API cần tận dụng cache HTTP. GraphQL phù hợp cho màn hình ghép nhiều dữ liệu hoặc cần các tập trường khác nhau, như danh sách gọn trên điện thoại và bảng điều khiển giảng viên. Hai cách có thể cùng tồn tại; GraphQL không thay REST.

## Kết quả chạy

Ảnh dưới đây ghi lại output thực tế của `Submission.GraphqlClient`: hai hình dạng dữ liệu, lỗi trường `score`, truy vấn `maxPoints` và số byte REST/GraphQL.

![Kết quả chạy client GraphQL và phép đo byte](docs/images/ket-qua-client.png)

## Đo kích thước phản hồi

Client đo số byte của body JSON nhận được cho REST `GET /api/assignments` và GraphQL query `id`, `title`, `isOpen`. Lần chạy cục bộ ngày 02/12/2026:

| Kiểu | Body phản hồi |
|---|---:|
| REST — đủ trường và danh sách lượt nộp | 627 byte |
| GraphQL — `id`, `title`, `isOpen` | 175 byte |

Với bộ dữ liệu mẫu này, GraphQL giảm 72,1% số byte body. Đây là phép đo cục bộ, không tính header HTTP hay độ trễ mạng; kết quả thay đổi khi sửa dữ liệu.

## Phá thử — kết quả chạy thật

Các request được gửi tới API đang chạy tại `http://localhost:5000`.

| Thao tác | Dự đoán | Kết quả | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | 400 | 400, `Truong khong ho tro: Title` | Tên field phân biệt hoa thường. |
| `{ assignments { id score } }` | 400 | 400, báo `score` không hỗ trợ | Executor chỉ cho phép field trong hợp đồng. |
| `{ assignments { title submissions { studentCode status } } }` | 400 | 400, báo dạng truy vấn không hỗ trợ | Bản học tập hiện chỉ đọc field Assignment ở một cấp. |
| `{ assignments { id id title } }` | 200, `id` chỉ xuất hiện một lần | 200, `id` xuất hiện một lần | Parser loại field trùng bằng `Distinct`. |
| `{ banana { id } assignments { id } }` | 200 trong parser Regex minh họa | 200 | Parser tìm selection `assignments` và bỏ qua root khác; đây là giới hạn, khác parser GraphQL chuẩn. |
| `GET /graphql` | 405 | 405 | Chỉ ánh xạ `POST /graphql`. |
| POST JSON không có `Content-Type` | 415 | 415 | ASP.NET Core không bind body JSON khi thiếu media type. |
| `{"q":"query { assignments { id } }"}` | 400 | 400, query rỗng | Tên khóa đầu vào phải là `query`. |

Ngoài bảng trên, `requests.http` có GET `/`, hai query hợp lệ, query sai, query rỗng, sai chữ hoa/thường, `maxPoints`, kiểm tra thiếu `Content-Type`, và REST để đối chiếu.

## Phạm vi bản học tập

`SimpleGraphqlExecutor` dùng Regex để minh họa luồng đọc field → kiểm tra → phân giải → tạo JSON. Đây không phải parser GraphQL đầy đủ: chưa hỗ trợ field lồng, argument, variable, alias, mutation, subscription hay giới hạn độ sâu/độ phức tạp. Bài toán thực tế nên dùng thư viện như Hot Chocolate hoặc GraphQL.NET và thêm kiểm soát truy vấn.

## Nộp bài

Tài liệu bài tập yêu cầu ít nhất 8 commit theo các bước và PR có tiêu đề `Bai4 - MSSV - Họ tên`. Thư mục làm việc ban đầu không có Git remote; PR cần được tạo trên fork/repo lớp của sinh viên.
