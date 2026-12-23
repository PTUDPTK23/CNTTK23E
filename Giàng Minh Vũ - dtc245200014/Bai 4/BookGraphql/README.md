# BookGraphql – Bài 4: REST và GraphQL

## 1. Mục tiêu

Minh họa một API kiểu GraphQL tối giản trên .NET 10. Máy chủ phân tích chuỗi truy vấn bằng Regex, chỉ trả các trường được yêu cầu và giữ năm cuốn sách mẫu trong bộ nhớ. Đây là bộ xử lý học tập tự viết, không dùng thư viện GraphQL hoặc cơ sở dữ liệu.

## 2. Kiến trúc máy chủ và máy khách

- `src/BookGraphql.Api`: ASP.NET Core Minimal API, dữ liệu `List<Book>`, endpoint `GET /` và `POST /graphql`.
- `src/BookGraphql.Client`: ứng dụng Console dùng `HttpClient` gửi ba truy vấn mẫu.
- `schema.graphql`: SDL mô tả hợp đồng của kiểu `Book` và `Query`.

## 3. SDL

```graphql
type Book {
  id: ID!
  title: String!
  author: String!
  year: Int
  genre: String
}

type Query {
  books: [Book!]!
}
```

## 4. Giải thích Regex

`ParseBookFields` dùng `books\s*{\s*(?<fields>[A-Za-z\s]+?)\s*}` để tìm phần chọn trường. `\s*` cho phép khoảng trắng tùy ý quanh dấu ngoặc; nhóm `fields` nhận chữ cái và khoảng trắng. Hàm trim, tách theo khoảng trắng và loại trường trùng bằng so sánh phân biệt hoa thường.

## 5. Giải thích ExecuteQuery

`ExecuteQuery` lần lượt từ chối query rỗng, kiểm tra cú pháp truy vấn `books { ... }`, rồi đối chiếu từng trường với danh sách `id`, `title`, `author`, `year`, `genre`. Query hợp lệ được ánh xạ qua `ShapeBook`; lỗi trả danh sách `errors` với HTTP 400.

## 6. Giải thích ShapeBook

`ShapeBook` dựng `Dictionary<string, object?>` và dùng `switch` cho từng trường yêu cầu. Vì vậy mỗi đối tượng sách chỉ chứa các trường được truy vấn; thứ tự phản hồi theo thứ tự trường yêu cầu và trường lặp không bị trả lặp.

## 7. Hướng dẫn chạy

Từ thư mục `BookGraphql`:

```powershell
dotnet restore
dotnet build
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
```

Mở terminal khác tại cùng thư mục để chạy client:

```powershell
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

Hoặc gửi các request trong `requests.http` khi API đang chạy.

## 8. Kết quả chạy thật

Đã chạy `dotnet restore` và `dotnet build` từ thư mục dự án: restore hoàn tất, build thành công với 0 cảnh báo và 0 lỗi. API đã chạy tại `http://localhost:5200`.

Client thực tế nhận HTTP 200 cho truy vấn rút gọn và truy vấn đầy đủ, với đủ 5 sách; kết quả rút gọn chỉ có `id`, `title`, còn kết quả đầy đủ có cả năm trường. Truy vấn `price` nhận HTTP 400 cùng lỗi `Trường không được hỗ trợ: price.`. Client kết thúc bình thường sau cả ba truy vấn.

## 9. Bảng phá thử

| Thao tác                | Dự đoán                       | Kết quả thật                                  | Giải thích                                    |
| ----------------------- | ----------------------------- | --------------------------------------------- | --------------------------------------------- |
| GET `/`                 | HTTP 200 và thông tin dịch vụ | HTTP 200, JSON `BookGraphqlApi` và `/graphql` | Endpoint giới thiệu API.                      |
| POST chọn `id title`    | HTTP 200, chỉ có hai trường   | HTTP 200, 5 sách, chỉ có `id`, `title`        | ShapeBook trả đúng trường yêu cầu.            |
| POST chọn đủ năm trường | HTTP 200, có đủ năm trường    | HTTP 200, 5 sách với đủ năm trường            | Tất cả trường đều được hỗ trợ.                |
| POST chọn `price`       | HTTP 400 và `errors`          | HTTP 400, `errors` nêu trường `price`         | `price` không thuộc danh sách cho phép.       |
| POST query rỗng         | HTTP 400 và `errors`          | HTTP 400, `Query không được để trống.`        | Query rỗng bị từ chối.                        |
| POST trường `Title`     | HTTP 400 và `errors`          | HTTP 400, `Title` không được hỗ trợ           | Tên trường được so khớp chính xác chữ thường. |
| GET `/graphql`          | HTTP 405                      | HTTP 405                                      | Endpoint chỉ khai báo POST.                   |
| POST thiếu Content-Type | HTTP 415                      | HTTP 415                                      | Body JSON yêu cầu Content-Type phù hợp.       |

## 10. Kết luận

Dự án minh họa luồng truy vấn sách đơn giản bằng Minimal API, Regex và switch, đồng thời phân biệt truy vấn hợp lệ với các trường không hỗ trợ. Bộ xử lý chỉ phục vụ mục tiêu học tập, không thay thế máy chủ GraphQL tiêu chuẩn.
