# EduSubmit GraphQL – Bài 4, Phần 3 ICTU

## 1. Giới thiệu

Dự án thực hành độc lập minh họa cách một API ASP.NET Core Minimal API có thể nhận truy vấn kiểu GraphQL, chỉ trả về trường được chọn, và đối chiếu phần dữ liệu REST đầy đủ với GraphQL. Dự án không dùng cơ sở dữ liệu hoặc thư viện máy chủ GraphQL.

## 2. Mục tiêu

- Tổ chức dữ liệu bài tập và lượt nộp trong bộ nhớ.
- Tạo endpoint REST và GraphQL trên cùng một bộ dữ liệu.
- Phân tích truy vấn nhỏ bằng Regex, kiểm tra trường bằng HashSet/Except và tạo kết quả bằng Dictionary/switch.
- Quan sát lỗi truy vấn và đo kích thước nội dung phản hồi thực tế.

## 3. Kiến trúc

- `Submission.GraphqlApi`: Minimal API với `GET /`, `GET /api/assignments`, `POST /graphql`.
- `SimpleGraphqlExecutor`: kiểm tra cú pháp giới hạn, tên trường và tạo hình dữ liệu được yêu cầu.
- `Submission.GraphqlClient`: gửi ba truy vấn minh họa, hiển thị phản hồi và đo byte REST/GraphQL.
- Dữ liệu dùng chung: danh sách ba `Assignment` trong bộ nhớ của API.

## 4. Cấu trúc thư mục

```text
GraphqlSubmissionSystem/
├── GraphqlSubmissionSystem.slnx
├── requests.http
├── README.md
└── src/
    ├── Submission.GraphqlApi/
    │   ├── Program.cs
    │   └── SimpleGraphqlExecutor.cs
    └── Submission.GraphqlClient/
        └── Program.cs
```

## 5. Năm câu hỏi thiết kế GraphQL

1. **Màn hình cần trường nào?** Mỗi màn hình chọn đúng các trường cần dùng, ví dụ dashboard lấy `id`, `title`, `isOpen`.
2. **Kiểu và quan hệ là gì?** `Assignment` có danh sách `Submission`; trong bài thực hành này, GraphQL chỉ công khai các trường scalar của Assignment và số lượt nộp tổng hợp.
3. **Điểm vào ở đâu?** `POST /graphql` nhận JSON có khóa `query`.
4. **Resolver lấy dữ liệu từ đâu?** Executor ánh xạ từ danh sách `Assignment` trong bộ nhớ; không truy cập cơ sở dữ liệu.
5. **Lỗi và giới hạn?** Query rỗng, cú pháp sai và trường không hỗ trợ trả HTTP 400. Bộ phân tích chỉ hỗ trợ `assignments { field ... }`, không hỗ trợ argument, alias, fragment hay trường lồng.

## 6. SimpleGraphqlExecutor

`Execute` từ chối query rỗng, xác nhận query đúng dạng `assignments { ... }`, rồi so các trường theo phân biệt hoa thường với tập hỗ trợ: `id`, `title`, `description`, `dueDate`, `isOpen`, `submissionCount`. Trường ngoài tập nhận lỗi, ví dụ `score` nhận `Truong khong ho tro: score.`. Query hợp lệ được xử lý bởi `ShapeAssignment`, dùng `Dictionary<string, object?>` và `switch` để chỉ tạo các cặp khóa/giá trị được yêu cầu. Trường lặp được loại bỏ.

Đây là bộ phân tích học tập dựa trên Regex, không phải triển khai đầy đủ đặc tả GraphQL.

## 7. submissionCount

`submissionCount` được tính trực tiếp bằng `assignment.Submissions.Count`: bài 1 có 2 lượt nộp, bài 2 có 1, bài 3 có 0. REST vẫn trả DTO đầy đủ, gồm `Description` và danh sách lượt nộp.

## 8. Hai truy vấn hợp lệ và một truy vấn lỗi

Client đã chạy thực tế: cả hai truy vấn hợp lệ trả HTTP 200. Truy vấn hạn nộp/số lượt nộp trả `submissionCount` lần lượt `2`, `1`, `0`. Truy vấn `score` trả HTTP 400 và errors `Truong khong ho tro: score.`. Client tiếp tục chạy sau lỗi và hoàn tất phần đo byte.

## 9. Đo byte REST và GraphQL

Client đếm độ dài byte UTF-8 của nội dung JSON thực tế nhận từ `GET /api/assignments` và `POST /graphql` với lựa chọn `id`, `title`, `isOpen`. Lần chạy xác minh trên bộ dữ liệu mẫu này: REST **564 byte**, GraphQL **207 byte**, giảm **63,3%**. Phần trăm được tính theo `(REST - GraphQL) / REST * 100`; các số đo không được cố định trong mã.

## 10. Bảng phá thử

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| GET `/` | 200 | HTTP 200, JSON có `EduSubmit GraphQL API` | Endpoint trả thông tin dịch vụ. |
| POST query dashboard hợp lệ | 200, chỉ có trường đã chọn | HTTP 200; 3 bài, mỗi bài chỉ có `id`, `title`, `isOpen` | Executor định hình mỗi Assignment theo selection set. |
| POST trường `score` | 400, có `errors` | HTTP 400; lỗi nêu `Truong khong ho tro: score.` | `score` không thuộc tập trường hỗ trợ. |
| POST query rỗng | 400, có `errors` | HTTP 400 | Query rỗng bị từ chối. |
| POST trường `Title` | 400, có `errors` | HTTP 400 | Tên trường phân biệt hoa thường. |
| POST thiếu Content-Type | 415 | HTTP 415 | ASP.NET Core không đọc body JSON khi thiếu media type phù hợp. |
| GET `/graphql` | 405 | HTTP 405 | Endpoint chỉ khai báo POST. |
| POST thân sai khóa `q` | 400 | HTTP 400 | Request yêu cầu thuộc tính `query`; tên khóa JSON phân biệt hoa thường. |

Các ca bổ sung cũng đã gửi thực tế: trường lồng `submissions`, `assignment(id: 1)` và `banana + assignments` đều HTTP 400; trường `id` lặp HTTP 200 và chỉ xuất hiện một lần trong mỗi kết quả. Tất cả request này có trong `requests.http`.

## 11. Chạy dự án

Từ thư mục `EduSubmit/GraphqlSubmissionSystem`:

```powershell
dotnet restore
dotnet build
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Mở terminal thứ hai tại cùng thư mục:

```powershell
dotnet run --project src/Submission.GraphqlClient
```

## 12. Kết luận

REST phù hợp khi cần endpoint tài nguyên ổn định và DTO đầy đủ. GraphQL hữu ích khi các màn hình cần các tập trường khác nhau và muốn giảm dữ liệu thừa. EduSubmit có thể dùng cả hai theo nhu cầu tích hợp; bài thực hành này chỉ minh họa khác biệt bằng dữ liệu mẫu.
