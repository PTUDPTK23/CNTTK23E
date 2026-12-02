# Báo cáo Thực hành Bài 4 – Phần 2: Kỹ thuật lập trình GraphQL với BookGraphql

- **Sinh viên thực hiện:** Trịnh Ngọc Tường
- **Mã sinh viên:** `dtc245200211`
- **Lớp:** K23.K1.D2.2627.CNTT K23E
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## 1. Cấu trúc thư mục `Bai4/BookGraphql`

```text
Bai4/BookGraphql/
├── BookGraphql.slnx                    # Solution gồm 2 project (Api và Client)
├── .gitignore                          # Chặn bin/, obj/, file tạm
├── README.md                           # Báo cáo kết quả chạy, Phá thử và Luyện tập PI 4.2
├── requests.http                       # Bộ 9 ca kiểm thử HTTP + Phá thử
├── anh/                                # Thư mục chứa ảnh chụp màn hình minh chứng
│   └── ket-qua-chay.png                # Ảnh chụp 2 terminal chạy thật (Slide 40)
└── src/
    ├── BookGraphql.Api/                # Máy chủ Minimal API + điểm cuối POST /graphql (cổng 5200)
    │   ├── BookGraphql.Api.csproj
    │   ├── Program.cs
    │   └── Properties/launchSettings.json
    └── BookGraphql.Client/             # Máy khách Console dùng HttpClient + JsonElement
        ├── BookGraphql.Client.csproj
        └── Program.cs
```

---

## 2. Kết quả chạy (Slide 40)

Chạy đồng thời 2 tiến trình (`BookGraphql.Api` ở cổng `5200` và `BookGraphql.Client`):
- **Terminal 1 (Máy chủ):** `dotnet run --project src/BookGraphql.Api --urls http://localhost:5200`
- **Terminal 2 (Máy khách):** `dotnet run --project src/BookGraphql.Client -- http://localhost:5200`

### Ảnh chụp màn hình kết quả chạy thật:

![Kết quả chạy BookGraphql](anh/ket-qua-chay.png)
*(Chụp màn hình 2 tiến trình chạy thật: Terminal 1 máy chủ đang chạy cổng 5200, Terminal 2 máy khách hiển thị đủ 3 khối kết quả từ cùng 1 URL `POST /graphql`.)*

### Ba khối kết quả thu được từ cùng điểm cuối `POST /graphql`:
1. **Truy vấn rút gọn (`id`, `title`):** Trả về `200 OK`, mỗi phần tử trong `data.books` chỉ có đúng **2 khóa** `"id"` và `"title"`.
2. **Truy vấn đầy đủ (`id`, `title`, `author`, `year`, `genre`):** Trả về `200 OK`, mỗi phần tử trong `data.books` có đủ **5 khóa**.
3. **Truy vấn lỗi (yêu cầu trường `price` không có trong lược đồ):** Máy chủ dừng ở bước kiểm tra lược đồ (nấc 3), trả về `400 Bad Request`, máy khách kiểm tra `!response.IsSuccessStatusCode` và in dòng lỗi `Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre` (không đọc `Data`).

---

## 3. Bảng Phá thử BookGraphql (Slide 41)

Thực hiện dự đoán trước, sau đó chạy kiểm chứng thật bằng `requests.http` và `BookGraphql.Client`:

| STT | Thao tác | Dự đoán của em | Kết quả thật (đã chạy) | Giải thích |
|:---:|---|---|---|---|
| **1** | Truy vấn `{ books { Title } }` | Lỗi `400` vì viết hoa chữ `T` không khớp tên trường `title` | `400`: `"Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"` | Danh sách trường hỗ trợ so sánh phân biệt hoa thường (`StringComparer.Ordinal`). |
| **2** | Truy vấn `{ book(id: 3) { title } }` | Lỗi `400` vì chưa hỗ trợ `book(id: ...)` | `400`: `"Truy van can co dang: query { books { id title } }."` | Bản học tập dùng Regex chỉ tìm cụm `books { ... }`, chưa hỗ trợ `argument` hay trường gốc khác. |
| **3** | Thân `{ "query": "" }` | Lỗi `400` báo truy vấn không được rỗng | `400`: `"Truy van GraphQL khong duoc rong."` | Bị chặn ngay ở nấc 1 trong `ExecuteQuery` (`string.IsNullOrWhiteSpace`). |
| **4** | Gửi `GET /graphql` | Lỗi `405 Method Not Allowed` | `405 Method Not Allowed` | Chỉ ánh xạ `app.MapPost("/graphql", ...)` nên phương thức `GET` bị từ chối. |
| **5** | Bỏ header `Content-Type` | Lỗi `415 Unsupported Media Type` | `415 Unsupported Media Type` | Model binding cho `GraphqlRequest` yêu cầu `Content-Type: application/json`. |
| **6** | Tắt máy chủ rồi chạy máy khách | Máy khách không kết nối được, báo lỗi mạng | `HttpRequestException: No connection could be made because the target machine actively refused it. (localhost:5200)` | Máy chủ và máy khách là 2 tiến trình độc lập; máy khách bắt ngoại lệ kết nối mạng an toàn không bị sập. |

---

## 4. Kiểm thử qua `requests.http` (9 ca)

| Ca | Yêu cầu | Kết quả mong đợi | Kết quả thực tế | Đánh giá |
|:---:|---|---|---|:---:|
| **1** | `GET /` | `200 OK` + JSON giới thiệu dịch vụ | `200 OK` | **ĐẠT** |
| **2** | `POST /graphql` (`id`, `title`) | `200 OK`, mỗi sách 2 trường | `200 OK` (không có khóa `hasErrors` thừa nhờ `[JsonIgnore]`) | **ĐẠT** |
| **3** | `POST /graphql` (5 trường) | `200 OK`, mỗi sách 5 trường | `200 OK` | **ĐẠT** |
| **4** | `POST /graphql` (trường `price`) | `400 Bad Request` + `errors` | `400 Bad Request` | **ĐẠT** |
| **5** | `POST /graphql` (`query: ""`) | `400 Bad Request` + `errors` | `400 Bad Request` | **ĐẠT** |
| **6** | `POST /graphql` (`Title` viết hoa) | `400 Bad Request` + `errors` | `400 Bad Request` | **ĐẠT** |
| **7** | `POST /graphql` (`book(id: 3)`) | `400 Bad Request` + `errors` | `400 Bad Request` | **ĐẠT** |
| **8** | `GET /graphql` | `405 Method Not Allowed` | `405 Method Not Allowed` | **ĐẠT** |
| **9** | `POST /graphql` thiếu `Content-Type: application/json` | `415 Unsupported Media Type` | `415 Unsupported Media Type` | **ĐẠT** |

---

## 5. Luyện tập PI 4.2: Viết truy vấn cho 3 màn hình BookGraphql mở rộng (Slide 47–48)

Dựa trên lược đồ mở rộng cho trước:
```graphql
type Book {
  id: ID!
  title: String!
  author: String!
  year: Int
  genre: String
}
type Query {
  books(genre: String): [Book!]!
  book(id: ID!): Book
}
type Mutation {
  addBook(title: String!, author: String!): Book!
}
```

### Câu A: Màn hình "Kệ sách Web" trên điện thoại (chỉ lấy tên sách thuộc thể loại `Web`) — *dùng argument viết thẳng*
```graphql
query {
  books(genre: "Web") {
    title
  }
}
```

### Câu B: Màn hình chi tiết (tên, tác giả, năm của cuốn có `id` do người dùng nhập) — *dùng variable*
```graphql
query ChiTiet($id: ID!) {
  book(id: $id) {
    title
    author
    year
  }
}
```
Phần `variables` gửi kèm trong thân JSON:
```json
{
  "variables": { "id": "3" }
}
```

### Câu C: Nút "Thêm sách" (`"Clean Architecture"` của `"Robert C. Martin"`, nhận lại `id` và `title`) — *dùng mutation*
```graphql
mutation {
  addBook(
    title: "Clean Architecture",
    author: "Robert C. Martin") {
    id
    title
  }
}
```

**Lưu ý tránh 3 lỗi cú pháp thường gặp:**
- Chuỗi trong GraphQL bắt buộc đặt trong ngoặc kép (`genre: "Web"`).
- Biến `$id` phải được khai báo kiểu ở đầu thao tác (`query ChiTiet($id: ID!)`).
- `addBook` trả về đối tượng `Book!` nên bắt buộc phải mở ngoặc nhọn chọn trường con `{ id title }`.

---

## 6. Hướng dẫn chạy kiểm tra

```powershell
# Di chuyển vào thư mục BookGraphql
cd "c:\Users\ADMIN\CNTTK23E\Trịnh Ngọc Tường - dtc245200211\Bai4\BookGraphql"

# Biên dịch toàn bộ solution
dotnet build

# Terminal 1: Khởi động máy chủ (cổng 5200)
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200

# Terminal 2: Chạy máy khách Console
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```
