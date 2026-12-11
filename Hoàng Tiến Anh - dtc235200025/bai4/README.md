# Bài 4: EduSubmit GraphQL — `GraphqlSubmissionSystem`

- **Sinh viên:** Hoàng Tiến Anh
- **MSSV:** `dtc235200025`
- **Thư mục mã nguồn:** `GraphqlSubmissionSystem/` (cổng mặc định: `http://localhost:5000`)

## Hướng dẫn build và chạy thử

Từ thư mục `GraphqlSubmissionSystem`:

```powershell
dotnet build

# Terminal 1 – Máy chủ API (cổng 5000)
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 – Máy khách console
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

---

## 1. Thiết kế (5 câu hỏi thiết kế GraphQL cho EduSubmit)

1. **Màn hình cần trường nào?**
   - **Danh sách gọn cho sinh viên:** `id`, `title`, `isOpen`.
   - **Bảng điều khiển giảng viên:** `id`, `title`, `dueDate`, `submissionCount`.
   - **Mở rộng BT1:** thêm `maxPoints` (truy vấn `id`, `title`, `maxPoints`).

2. **Kiểu và quan hệ là gì?**
   Mỗi `Assignment` có nhiều `Submission`:
   ```graphql
   type Assignment {
     id: ID!
     title: String!
     description: String
     dueDate: String
     isOpen: Boolean!
     maxPoints: Int!
     submissionCount: Int!
     submissions: [Submission!]!
   }

   type Submission {
     studentCode: String!
     status: String!
   }

   type Query {
     assignments: [Assignment!]!
   }
   ```

3. **Điểm vào ở đâu?**
   - Trường gốc `Query.assignments` qua một điểm cuối duy nhất `POST /graphql`.
   - Ngoài ra có `GET /` (thông tin dịch vụ) và `GET /api/assignments` (REST đầy đủ dùng để đo và so sánh số byte).

4. **Resolver lấy dữ liệu từ đâu?**
   Trong `SimpleGraphqlExecutor.ShapeAssignment`:
   - `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc trực tiếp từ thuộc tính `Assignment`.
   - `dueDate`: định dạng `DateOnly` thành chuỗi `"yyyy-MM-dd"` để khớp kiểu `String`.
   - `submissionCount`: trường tính ra từ `assignment.Submissions.Count`, giúp máy khách không phải tải toàn bộ mảng `submissions`.

5. **Lỗi và giới hạn?**
   - **Nấc 1:** truy vấn rỗng / chỉ có khoảng trắng → `400 Bad Request` (`"Truy van GraphQL khong duoc rong."`).
   - **Nấc 2:** không khớp dạng `assignments { ... }` → `400 Bad Request` (`"Truy van can co dang: query { assignments { id title } }."`).
   - **Nấc 3:** có trường ngoài `SupportedAssignmentFields` (phân biệt hoa/thường theo `StringComparer.Ordinal`) → `400 Bad Request` (`"Truong khong ho tro: ..."`).
   - **Giới hạn bản học tập:** Regex tối giản chưa hỗ trợ truy vấn lồng (`submissions { ... }`), argument, variable, alias; hệ thống thực tế dùng Hot Chocolate / GraphQL.NET.

---

## 2. Giải thích & So sánh

### Vì sao dùng `Dictionary<string, object?>` (máy chủ) và `JsonElement?` (máy khách)?
- **Ở máy chủ (`ShapeAssignment` trả về `Dictionary<string, object?>`):** Tập trường trong phản hồi GraphQL thay đổi theo từng truy vấn lúc chạy (*runtime*). Nếu dùng `record`/DTO cố định, các trường không được hỏi vẫn xuất hiện trong JSON với giá trị `null`. `Dictionary<string, object?>` chỉ thêm đúng các khóa trong `requestedFields`, đảm bảo JSON trả về không thừa khóa nào.
- **Ở máy khách (`GraphqlResponse` dùng `JsonElement? Data`):** Mỗi màn hình gửi một truy vấn có hình dạng khác nhau tới cùng `POST /graphql`, nên máy khách cũng không thể ép vào một DTO cố định. `JsonElement?` của `System.Text.Json` cho phép kiểm tra `IsSuccessStatusCode` và `Errors` trước, rồi đọc/tuần tự hóa linh hoạt phần `Data` theo đúng trường đã hỏi.

### Vì sao GraphQL nhẹ byte hơn REST ở màn hình danh sách?
- Ở màn hình danh sách sinh viên, giao diện chỉ cần 3 trường (`id`, `title`, `isOpen`).
- `GET /api/assignments` (REST) trả về toàn bộ thuộc tính của cả 3 bài tập kèm `description`, `dueDate`, `maxPoints` và mảng `submissions` lồng bên trong (mốc tham chiếu trên slide là **596 byte**, tăng thêm nếu thêm trường hoặc thêm lượt nộp).
- `POST /graphql` với `compactQuery` chỉ trả đúng `id`, `title`, `isOpen` cho 3 bài tập (mốc slide **207 byte**, giảm ~65%), tránh *over-fetching*.
- **Số đo thực tế trên máy khi chạy `Submission.GraphqlClient`:** *(chạy `dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000` và điền số byte in ra tại đây)*
  - `REST GET /api/assignments`: `... byte`
  - `GraphQL POST /graphql`: `... byte`

### Khi nào dùng REST hay GraphQL cho EduSubmit?
- **Giữ REST (`/api/...`)** cho thao tác cốt lõi (tạo bài tập, nộp bài / gửi tệp, đọc chi tiết một tài nguyên đơn lẻ) vì hợp đồng đơn giản, tận dụng chuẩn HTTP status và bộ nhớ đệm HTTP (`GET`, `ETag`, CDN).
- **Dùng GraphQL (`POST /graphql`)** cho các màn hình đọc tổ hợp nhiều góc nhìn (danh sách gọn trên di động, bảng điều khiển giảng viên tổng hợp `dueDate`, `submissionCount`, ...) nhằm khắc phục *over-fetching*, *under-fetching* và *phình điểm cuối*.

---

## 3. Phá thử (Bảng kiểm thử biên và lỗi)

> Thực thi các ca tương ứng trong `GraphqlSubmissionSystem/requests.http` (khi `Submission.GraphqlApi` đang chạy ở cổng `5000`) và đối chiếu kết quả thực tế.

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| `POST /graphql` với `{ assignments { Title } }` | `400` vì `Title` viết hoa chữ đầu | `400 Bad Request` — `"Truong khong ho tro: Title."` | Kiểm tra trường dùng `StringComparer.Ordinal` phân biệt hoa/thường. |
| `POST /graphql` với `{ assignments { title submissions { status } } }` | `400` vì bản tối giản chưa hỗ trợ lồng `{ }` | `400 Bad Request` — `"Truy van can co dang: query { assignments { id title } }."` | Regex `[A-Za-z\s]+?` không khớp khi có `{` lồng bên trong nên rơi vào nấc 2. |
| `POST /graphql` với `{ "query": "" }` | `400` vì truy vấn rỗng | `400 Bad Request` — `"Truy van GraphQL khong duoc rong."` | Bị chặn ngay ở nấc 1 (`string.IsNullOrWhiteSpace(query)`). |
| `POST /graphql` bỏ header `Content-Type` | `415` do thiếu kiểu dữ liệu thân JSON | `415 Unsupported Media Type` | Minimal API yêu cầu `Content-Type: application/json` khi bind `GraphqlRequest`. |
| `GET /graphql?query={assignments{id}}` | `405` do chỉ ánh xạ `POST` | `405 Method Not Allowed` | Máy chủ chỉ đăng ký `app.MapPost("/graphql", ...)`. |
| `POST /graphql` với thân `{ "q": "..." }` | `400` do `Query` bị `null` | `400 Bad Request` — `"Truy van GraphQL khong duoc rong."` | Tên khóa `"q"` không khớp thuộc tính `Query`, model binding gán `null` → nấc 1. |
| Tắt máy chủ rồi chạy `Submission.GraphqlClient` | Máy khách báo lỗi kết nối, không văng ngoại lệ chưa bắt | In `"Loi ket noi may chu (http://localhost:5000): ..."` và kết thúc an toàn | `SendGraphqlQueryAsync` và `ComparePayloadSizeAsync` bắt `HttpRequestException`. |

