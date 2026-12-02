# Bài 4: EduSubmit GraphQL – Điểm cuối `/graphql` cho danh sách bài tập (.NET 10)

- **Sinh viên thực hiện:** Vàng Thị Sinh  
- **Mã sinh viên:** dtc241200007   

---

## 1. Cấu trúc thư mục

~~~text
GraphqlSubmissionSystem/
├── GraphqlSubmissionSystem.slnx
├── README.md
├── requests.http
└── src/
    ├── Submission.GraphqlApi/      # Máy chủ Minimal API (cổng 5000) + SimpleGraphqlExecutor.cs
    └── Submission.GraphqlClient/   # Máy khách Console gửi 2 truy vấn hợp lệ + 1 truy vấn lỗi & đo byte
~~~

---

## 2. Thiết kế và giải thích (5 câu hỏi thiết kế)

1. **Màn hình cần trường nào?**  
   - Danh sách bài tập cho sinh viên: `id`, `title`, `isOpen`.  
   - Bảng điều khiển cho giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
2. **Kiểu và quan hệ là gì?**  
   - `Assignment` gồm `Id`, `Title`, `Description`, `DueDate`, `IsOpen`, `Submissions` (`List<Submission>`).  
   - `Submission` gồm `StudentCode`, `Status`; mỗi `Assignment` có nhiều `Submission`.
3. **Điểm vào ở đâu?**  
   - Điểm cuối HTTP duy nhất `POST /graphql` (cùng `GET /` giới thiệu dịch vụ trên cổng `5000`), thao tác đọc chính trên `assignments`.
4. **Resolver lấy dữ liệu từ đâu?**  
   - `id`, `title`, `description`, `isOpen` đọc trực tiếp từ thuộc tính `Assignment` trong bộ nhớ.  
   - `dueDate` định dạng chuỗi `yyyy-MM-dd` từ `DateOnly`.  
   - `submissionCount` là trường tính ra bởi resolver qua `assignment.Submissions.Count`, giúp máy khách không cần tải cả mảng `Submissions` rồi tự đếm.
5. **Lỗi và giới hạn?**  
   - Truy vấn rỗng, sai cú pháp/dạng hoặc hỏi trường không hỗ trợ trả HTTP `400 Bad Request` kèm mảng `errors` rõ ràng; truy vấn hợp lệ trả `200 OK` kèm `data`.  
   - Máy khách kiểm tra trạng thái HTTP và `errors` trước khi đọc `JsonElement` của `data`.

---

## 3. Hướng dẫn chạy và kiểm thử

### Terminal 1 – Chạy máy chủ `Submission.GraphqlApi` (cổng 5000)
~~~powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
~~~

### Terminal 2 – Chạy máy khách `Submission.GraphqlClient`
~~~powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
~~~

---

## 4. Kết quả chạy thực tế và so sánh byte REST vs GraphQL

1. **Truy vấn gọn cho danh sách bài tập (`id`, `title`, `isOpen`):**  
   Trả về `200 OK` với 3 bài tập, mỗi phần tử chỉ có đúng 3 khóa `id`, `title`, `isOpen` (tránh truy xuất thừa `description`, `dueDate`, `submissions`).

   ![Truy vấn gọn danh sách bài tập](anh/01_truy_van_gon.png)

2. **Truy vấn cho bảng điều khiển giảng viên (`id`, `title`, `dueDate`, `submissionCount`):**  
   Trả về `200 OK` với `dueDate` dạng `yyyy-MM-dd` và `submissionCount` tính qua resolver (`2`, `1`, `0`).

   ![Truy vấn bảng điều khiển giảng viên](anh/02_bang_dieu_khien_gv.png)

3. **Truy vấn lỗi trường không hỗ trợ (`id`, `score`):**  
   Trả về `400 Bad Request` với `"Truong khong ho tro: score."`; máy khách đọc lỗi trước và không dùng `data`.
4. **So sánh kích thước phản hồi cho màn hình danh sách:**  
   - REST `GET /api/assignments` (đủ mọi trường): **603 byte** (gửi kèm mô tả, hạn nộp và toàn bộ lượt nộp).  
   - GraphQL `POST /graphql` (`id`, `title`, `isOpen`): **189 byte** (nhẹ hơn ~68,7% nhờ chỉ chọn đúng các trường cần hiển thị).

   ![Truy vấn lỗi 400 và so sánh số byte REST vs GraphQL](anh/03_loi400_va_so_sanh_byte.png)
   
---

## 5. Bảng Phá thử (Break-Test – 8 ca)

| STT | Thao tác kiểm thử | Dự đoán trước khi chạy | Kết quả chạy thật | Giải thích nguyên nhân |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Truy vấn sai chữ hoa/thường: `{ assignments { Title } }` | Báo lỗi `400 Bad Request` do `Title` khác `title` | `400 Bad Request`: `"Truong khong ho tro: Title."` | Kiểm tra tập trường hỗ trợ dùng `StringComparer.Ordinal` nên phân biệt hoa/thường. |
| 2 | Truy vấn lồng chưa hỗ trợ: `{ assignments { title submissions { status } } }` | Trả `400 Bad Request` vì bộ phân tích đơn giản chưa đọc `{ }` lồng | `400 Bad Request`: `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ khớp mẫu phẳng `assignments { ... }`, chưa phân tích lồng quan hệ. |
| 3 | Truy vấn có tham số: `{ assignment(id: 1) { title } }` | Trả `400 Bad Request` vì chưa hỗ trợ argument `assignment(id: ...)` | `400 Bad Request`: `"Truy van can co dang: query { assignments { id title } }."` | Chưa hỗ trợ cú pháp đối số trên trường truy vấn. |
| 4 | Truy vấn lặp trường: `{ assignments { id id title } }` | Trả `200 OK`, trường `id` không bị lặp đôi | `200 OK`, mỗi bài tập chỉ xuất hiện `id` một lần | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng. |
| 5 | Truy vấn rỗng: `{ "query": "" }` | Bị chặn ngay ở nấc 1 với `400 Bad Request` | `400 Bad Request`: `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `Execute` kiểm tra `string.IsNullOrWhiteSpace(query)` trước tiên. |
| 6 | Gửi phương thức `GET /graphql` | Trả `405 Method Not Allowed` | `405 Method Not Allowed` | Endpoint chỉ đăng ký `app.MapPost("/graphql", ...)`. |
| 7 | Thiếu header `Content-Type: application/json` khi `POST /graphql` | Trả `415 Unsupported Media Type` | `415 Unsupported Media Type` | ASP.NET Core yêu cầu `Content-Type: application/json` để đọc thân yêu cầu JSON. |
| 8 | Gửi thân JSON sai khóa `{"q": "..."}` (`Query` bị `null`) | Bị chặn ở nấc kiểm tra rỗng với `400 Bad Request` | `400 Bad Request`: `"Truy van GraphQL khong duoc rong."` | `GraphqlRequest.Query` không khớp khóa `"q"` nên nhận giá trị `null` và rơi vào nấc 1. |
