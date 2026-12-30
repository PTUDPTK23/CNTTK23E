# Bảng Phá thử BookGraphql

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|---|---|---|---|
| Truy vấn `{ books { Title } }` | Lỗi 400 báo trường `Title` không hợp lệ vì khác chữ hoa/thường với `title` | `400` `{"data":null,"errors":["Truong khong ho tro: Title. Chi ho tro: id, title, author, year, genre."]}` | `supportedFields` dùng `StringComparer.Ordinal` nên phân biệt hoa thường (`Title` ≠ `title`). |
| `{ book(id: 3) { title } }` | Lỗi 400 vì sai cú pháp `books { ... }` và chưa hỗ trợ tham số `(id: 3)` | `400` `{"data":null,"errors":["Truy van can co dang: { books { id title } }"]}` | Regex của `ParseBookFields` chỉ bắt `books\s*\{...\}` ở bản tối giản, chưa hỗ trợ `book(...)` hay argument. |
| Thân `{ "query": "" }` | Lỗi 400 báo truy vấn không được rỗng | `400` `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Chạm **nấc 1** của `ExecuteQuery` (`string.IsNullOrWhiteSpace(query)`). |
| `GET /graphql` | Lỗi `405 Method Not Allowed` vì `/graphql` chỉ map `POST` | `405 Method Not Allowed` | Server chỉ đăng ký `app.MapPost("/graphql", ...)` nên phương thức `GET` không được phép. |
| Bỏ header `Content-Type` | Lỗi `415 Unsupported Media Type` vì model binding yêu cầu JSON | `415 Unsupported Media Type` (`BadHttpRequestException: Expected a supported JSON media type but got ""`) | ASP.NET Core minimal API bind tham số `GraphqlRequest` từ body JSON nên bắt buộc `Content-Type: application/json`. |
| Tắt máy chủ rồi chạy máy khách | Máy khách ném `HttpRequestException` (từ chối kết nối ở cổng 5200) | `System.Net.Http.HttpRequestException: No connection could be made because the target machine actively refused it. (localhost:5200)` (`SocketException 10061`) | Máy chủ và máy khách là hai tiến trình độc lập giao tiếp qua HTTP; khi server tắt thì cổng 5200 không có tiến trình lắng nghe. |
