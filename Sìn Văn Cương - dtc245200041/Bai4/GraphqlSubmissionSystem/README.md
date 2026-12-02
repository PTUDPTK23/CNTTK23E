# Bài 4: EduSubmit GraphQL (`GraphqlSubmissionSystem`)

## 1. Thiết kế (5 câu hỏi thiết kế GraphQL)
1. **Màn hình cần trường nào?**
   - Màn hình danh sách bài tập cho sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `maxPoints`, `submissionCount`.
2. **Kiểu và quan hệ là gì?**
   - Kiểu `Assignment` gồm: `id: ID!`, `title: String!`, `description: String`, `dueDate: String!`, `isOpen: Boolean!`, `maxPoints: Int!`, `submissionCount: Int!`. Một `Assignment` có danh sách nhiều `Submission` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - `Query.assignments` thông qua điểm cuối duy nhất `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường `id`, `title`, `description`, `isOpen`, `maxPoints` đọc trực tiếp từ thuộc tính của `Assignment`.
   - `dueDate` định dạng từ `DateOnly` sang chuỗi `yyyy-MM-dd`.
   - `submissionCount` là trường tính toán động từ `Submissions.Count`.
5. **Lỗi và giới hạn xử lý thế nào?**
   - Truy vấn rỗng, sai cú pháp `assignments { ... }`, hoặc chứa trường ngoài danh sách hỗ trợ đều bị chặn trước khi thực thi và trả về HTTP `400 Bad Request` kèm mảng `errors`. Truy vấn hợp lệ trả về HTTP `200 OK` kèm đối tượng `data`.

## 2. Giải thích kỹ thuật
- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ (`ShapeAssignment`)?**
  - Hình dạng JSON trả về của GraphQL thay đổi linh hoạt theo từng truy vấn của máy khách (không dùng DTO cố định như REST). `Dictionary<string, object?>` cho phép chỉ thêm đúng các khóa được hỏi; các trường không được yêu cầu sẽ không xuất hiện trong JSON thay vì bị tuần tự hóa thành `null`.
- **Vì sao dùng `JsonElement?` ở máy khách (`GraphqlResponse`)?**
  - Vì mỗi truy vấn trả về một cấu trúc JSON khác nhau, máy khách không thể dùng một `record` C# cố định để ánh xạ. `JsonElement?` cho phép đọc động cây JSON theo đúng các trường đã yêu cầu.
- **Chọn REST hay GraphQL cho EduSubmit?**
  - Nên **kết hợp cả hai**: Giữ **REST** cho các thao tác nghiệp vụ cốt lõi có ranh giới rõ ràng và cần tận dụng bộ nhớ đệm HTTP (tạo bài tập, nộp bài, tải tệp); dùng **GraphQL** cho các màn hình tổng hợp nhiều dữ liệu (như bảng điều khiển giảng viên hoặc ứng dụng di động sinh viên) để tránh *over-fetching* và *under-fetching*.

## 3. Bảng kết quả phá thử (Thí nghiệm)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| `{ assignments { Title } }` | Lỗi 400 báo không tìm thấy trường | `400 Bad Request`: `"Truong khong ho tro: Title..."` | Kiểm tra danh sách trường phân biệt chữ hoa/thường (`StringComparer.Ordinal`). |
| `{ assignment(id: 1) { title } }` | Lỗi 400 do sai cú pháp | `400 Bad Request`: `"Truy van can co dang..."` | Bản thực thi tối giản chưa hỗ trợ `argument` và trường gốc số ít `assignment`. |
| `{ assignments { id id title } }` | Trả về 200, trường `id` không bị lặp | `200 OK`, mỗi phần tử chỉ có 1 khóa `id` và `title` | Hàm `ParseAssignmentFields` dùng `.Distinct()` để loại bỏ trường trùng lặp. |
| Gửi `POST /graphql` thiếu header `Content-Type` | Lỗi 415 từ chối định dạng | `415 Unsupported Media Type` | Minimal API yêu cầu `Content-Type: application/json` để thực hiện model binding vào `GraphqlRequest`. |
| Gửi `GET /graphql?query=...` | Lỗi 405 sai phương thức | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ duy nhất `app.MapPost("/graphql", ...)`. |

## 4. Hướng dẫn chạy & Kết quả thực tế
- **Terminal 1 (Máy chủ):**
  ```bash
  dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000