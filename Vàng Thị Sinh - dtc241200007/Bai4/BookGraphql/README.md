@'
# Bài 4: BookGraphql – Dịch vụ GraphQL tối giản bằng ASP.NET Core (.NET 10)

- **Sinh viên thực hiện:** Vàng Thị Sinh  
- **Mã sinh viên:** dtc241200007  
 

---

## 1. Cấu trúc thư mục

~~~text
BookGraphql/
├── BookGraphql.slnx
├── README.md
├── requests.http
└── src/
    ├── BookGraphql.Api/        # Máy chủ Minimal API cung cấp endpoint POST /graphql
    └── BookGraphql.Client/     # Máy khách Console gửi 3 truy vấn mẫu tới API
~~~

---

## 2. Hướng dẫn chạy và kiểm thử

### Bước 1: Chạy máy chủ `BookGraphql.Api` (Terminal 1)
~~~powershell
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
~~~

### Bước 2: Chạy máy khách `BookGraphql.Client` (Terminal 2)
~~~powershell
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
~~~

---

## 3. Kết quả chạy thực tế (3 truy vấn từ `BookGraphql.Client`)

1. **Truy vấn rút gọn (`query { books { id title } }`):**  
   Trả về HTTP `200 OK` với danh sách 5 cuốn sách, mỗi đối tượng chỉ chứa đúng 2 khóa `id` và `title` (không truyền dư dữ liệu `author`, `year`, `genre` — giải quyết triệt để vấn đề *over-fetching*).
2. **Truy vấn đầy đủ (`query { books { id title author year genre } }`):**  
   Trả về HTTP `200 OK` với đầy đủ thông tin của cả 5 cuốn sách trong chỉ một lần gọi `POST /graphql` (giải quyết vấn đề *under-fetching*).
3. **Truy vấn lỗi (`query { books { id price } }`):**  
   Trả về HTTP `400 Bad Request` với phản hồi chuẩn hóa:
   ~~~json
   {
     "data": null,
     "errors": [
       "Truong khong ho tro: price."
     ]
   }
   ~~~

---

## 4. Bảng phá thử (Break-Test)

| STT | Thao tác kiểm thử | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích nguyên nhân |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Gửi truy vấn sai chữ hoa/thường: `{ books { Title } }` | Máy chủ báo lỗi `400 Bad Request` vì tên trường không khớp lược đồ | `400 Bad Request`: `"Truong khong ho tro: Title."` | Nấc 3 của `ExecuteQuery` dùng `HashSet<string>(StringComparer.Ordinal)` nên phân biệt chữ hoa và chữ thường (`Title` khác `title`). |
| 2 | Gửi truy vấn có tham số: `{ book(id: 3) { title } }` | Máy chủ từ chối với mã `400 Bad Request` do chưa hỗ trợ argument | `400 Bad Request`: `"Truy van can co dang: query { books { id title } }."` | Biểu thức chính quy ở `ParseBookFields` chỉ khớp mẫu `books { ... }`, bản học tập chưa phân tích cú pháp tham số `book(id: ...)`. |
| 3 | Gửi thân JSON có chuỗi truy vấn rỗng: `{ "query": "" }` | Bị chặn ngay ở bước kiểm tra đầu tiên và trả về `400 Bad Request` | `400 Bad Request`: `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery` kiểm tra `string.IsNullOrWhiteSpace(query)` và dừng sớm trước khi phân tích Regex. |
| 4 | Gửi phương thức `GET` tới `/graphql` | Trả về lỗi `405 Method Not Allowed` do sai phương thức HTTP | `405 Method Not Allowed` | Ứng dụng chỉ ánh xạ `app.MapPost("/graphql", ...)` nên không chấp nhận phương thức `GET`. |
| 5 | Gửi `POST /graphql` thiếu header `Content-Type: application/json` | Trả về lỗi `415 Unsupported Media Type` | `415 Unsupported Media Type` | Minimal API mặc định yêu cầu `Content-Type: application/json` để deserialize thân yêu cầu thành `GraphqlRequest`. |

---

## 5. Luyện tập PI 4.2 – Thiết kế truy vấn cho BookGraphql mở rộng

### Câu A: Màn hình "Kệ sách Web" trên điện thoại (chỉ lấy tên sách thuộc thể loại `"Web"`)
~~~graphql
query {
  books(genre: "Web") {
    title
  }
}
~~~

### Câu B: Màn hình chi tiết sách (lấy tên, tác giả, năm xuất bản theo `id` truyền qua biến)
~~~graphql
query ChiTietSach($id: ID!) {
  book(id: $id) {
    title
    author
    year
  }
}
~~~
Biến đầu vào (`Variables`):
~~~json
{
  "id": "3"
}
~~~

### Câu C: Nút "Thêm sách" (thêm cuốn `"Clean Architecture"` của `"Robert C. Martin"`, nhận lại `id` và `title`)
~~~graphql
mutation {
  addBook(title: "Clean Architecture", author: "Robert C. Martin") {
    id
    title
  }
}
