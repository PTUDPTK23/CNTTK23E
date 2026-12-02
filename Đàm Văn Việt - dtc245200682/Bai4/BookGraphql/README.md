# BookGraphql · Phần nộp trước 12h

**Đàm Văn Việt · dtc245200682 · Viet0810**  
Email: dtc245200682@ictu.edu.vn · Ngày thực hành 02/12/2026.

Theo phần 2, trang 30–49 của đề và quy định bổ sung: máy chủ `/graphql`, máy khách HttpClient, 3 truy vấn, bảng phá thử ≥4 dòng, PI 4.2 **viết tay**. Phần này nộp vào `<Họ tên - MSSV>/Bai4/BookGraphql`, cùng PR với EduSubmit.

## Chạy

Cần .NET SDK 10, không thêm NuGet. Mở tại thư mục **Bai4** (bản làm việc `D:\ptudpt\bai4`), giữ kèm `Shared/GraphqlHttp.cs`:

```powershell
dotnet build BookGraphql/BookGraphql.slnx
# Terminal 1
dotnet run --project BookGraphql/src/BookGraphql.Api --no-launch-profile --urls http://localhost:5200
# Terminal 2
dotnet run --project BookGraphql/src/BookGraphql.Client -- http://localhost:5200
```

GET `/` trả `{"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}`. Client tự chạy 3 khối rồi thoát. Lỗi price là ca chủ động, exit 0 khi cả hai ca hợp lệ và ca lỗi đúng dự kiến; lỗi mạng/timeout/JSON ngoài dự kiến trả exit 1.

## Thiết kế · 5 câu hỏi

| Câu hỏi | Quyết định |
|---|---|
| 1. Màn hình cần gì? | Danh sách: id,title. Chi tiết: id,title,author,year,genre. Ca lỗi: id,price. |
| 2. Kiểu/quan hệ? | Book có 5 trường; Query.books trả danh sách 5 cuốn. Xem [schema.graphql](schema.graphql). |
| 3. Điểm vào? | POST /graphql, JSON `{ "query": "..." }`. GET / giới thiệu; GET /graphql không được ánh xạ. |
| 4. Resolver lấy ở đâu? | BookStore.Books trong RAM; switch lấy thuộc tính Book, Dictionary chỉ giữ khóa được chọn. |
| 5. Lỗi/giới hạn? | Query rỗng → 400; Regex không khớp → 400; tên trường không có → 400; hợp lệ → 200. Chỉ chọn trường phẳng, chưa có argument. |

SDL dùng camelCase, record C# PascalCase. `[Book!]!` là danh sách không null, phần tử không null, có thể rỗng. `year: Int` cho phép null trong hợp đồng dù dữ liệu mẫu hiện đủ năm. `ID` lưu int và xuất số theo code mẫu của bài giảng.

Luồng: client gửi văn bản → ASP.NET bind GraphqlRequest → Regex đọc trường → đối chiếu SupportedFields theo Ordinal → ShapeBook → JSON `data/errors`. `[JsonIgnore]` loại HasErrors khỏi phản hồi.

**Dictionary** giúp không xuất author/year/genre nếu truy vấn chỉ hỏi id/title. **JsonElement** ở client phù hợp data có nhiều hình dạng; client đọc HTTP, errors rồi data. Có xử lý errors ngay cả khi HTTP 200, JSON hỏng, phong bì sai, lỗi kết nối và timeout 5 giây. Không dùng EnsureSuccessStatusCode trước khi đọc lỗi GraphQL.

## Nhật ký 8 bước

| Bước trong đề | Đã thực hiện |
|---|---|
| 1 | Solution BookGraphql, 2 project Api/Client, .gitignore bin/obj. |
| 2 | schema.graphql, record Book, 5 sách trong BookStore, THIET-KE ghi trước triển khai. |
| 3 | GET / và MapPost /graphql, mặc định 5200. |
| 4 | ParseBookFields: gộp khoảng trắng, Regex nhóm fields, Split, Distinct. |
| 5 | ExecuteQuery: rỗng → dạng → SupportedFields → thực thi. |
| 6 | ShapeBook dùng Dictionary + switch 5 trường. |
| 7 | GraphqlResponse data/errors, HasErrors JsonIgnore, 200/400. |
| 8 | Client 3 truy vấn, 13 request, chạy phá thử, ghi log; ảnh và PR còn chờ. |

Mã được commit thực tế trong quá trình triển khai chung Bài 4; xem `git log --oneline` ở thư mục Bai4. Không dựng lại lịch sử hay dùng commit Bài 3.

## Kết quả chạy

Lần kiểm chứng ngày 02/12/2026: solution **0 Warning(s), 0 Error(s)**. Client exit 0:

| Khối | Kết quả thật |
|---|---|
| `query { books { id title } }` | 200, 5 phần tử, mỗi phần tử đúng 2 khóa |
| `query { books { id title author year genre } }` | 200, 5 phần tử, mỗi phần tử đúng 5 khóa |
| `query { books { id price } }` | 400, `Truong khong ho tro: price...`, data=null |

Ví dụ dữ liệu của cuốn đầu ở truy vấn gọn: `{"id":1,"title":"C# in Depth"}`. Truy vấn đầy đủ bổ sung `author="Jon Skeet"`, `year=2019`, `genre="Programming"`. Không xuất khóa không được hỏi, kể cả null.

Log gốc: [build](../evidence/build-book.txt), [3 kết quả client](../evidence/client-book.txt), [HTTP request/response](../evidence/results.json). Toàn bộ [13 ca trong requests.http](requests.http) đã chạy; đây không phải danh sách kết quả suy đoán.

**Đã xem 3 ảnh terminal sinh viên gửi trong chat:** máy chủ lắng nghe localhost:5200; client rút gọn 200/240 byte, đầy đủ 200/533 byte, lỗi price 400/105 byte rồi về dấu nhắc. **Chưa có tệp ảnh trong workspace** để chèn và commit. Không cần chụp lại; lưu 3 ảnh gốc theo [hướng dẫn](../HUONG-DAN-CHUP-ANH.md). Không dùng ảnh tự tạo, ảnh của bài khác hay ảnh mạng.

## Phá thử · dự đoán và thực tế

Dự đoán cốt lõi được lưu trong [THIET-KE.md](../THIET-KE.md) từ commit B1, trước khi chạy kiểm thử. Bảng có 6 ca, vượt yêu cầu tối thiểu 4.

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| B06 `{ books { Title } }` | 400 | 400, errors chứa Title | SupportedFields so sánh Ordinal, phân biệt hoa thường. |
| B09 `{ book(id: 3) { title } }` | 400 | 400, `Truy van can co dang...` | Regex chỉ đọc books { trường phẳng }, không argument. |
| B05 body `{ "query": "" }` | 400 | 400, `khong duoc rong` | Nấc kiểm tra đầu tiên. |
| B08 GET /graphql | 405 | 405, Allow: POST | Chỉ ánh xạ MapPost. |
| B07 POST không Content-Type | 415 | 415, body rỗng | ASP.NET từ chối trước executor. verify.py gửi HTTP thô, không tự thêm header. |
| Tắt API rồi chạy client | Báo lỗi mạng, exit 1 | `No connection could be made...`, exit 1, không Unhandled exception | Hai tiến trình độc lập; catch HttpRequestException. |

Ca offline có [log riêng](../evidence/offline-book.txt). Kiểm thử tự động còn kiểm tra trùng id, chỉ hỏi title, sai khóa q, JSON hỏng; client với HTTP 200 có errors, HTTP 502 HTML, JSON scalar, thiếu phong bì và timeout. Chi tiết ở [README tổng](../README.md).

## PI 4.2 · ba truy vấn A, B, C

Đây là bài **viết tay** theo lược đồ BookGraphql **mở rộng trên trang 47**, không thuộc endpoint cơ bản đang chạy. Bản văn bản ở [exercises/queries.graphql](../exercises/queries.graphql). Đã nhận ảnh trang giấy có họ tên/MSSV và đủ A/B/C trong chat; chưa có tệp ảnh trong workspace để chèn vào báo cáo. Khi soát bản viết tay, khóa JSON gửi biến ở B phải là `id`, không có `$`; chuỗi thể loại ở A là `"Web"` với W hoa.

```graphql
# A: kệ sách Web, chỉ tên
query {
  books(genre: "Web") { title }
}

# B: chi tiết cuốn theo ID nhập
query ChiTiet($id: ID!) {
  book(id: $id) { title author year }
}
# Giá trị gửi riêng trong JSON: "variables": { "id": "3" }

# C: thêm sách, chỉ nhận id và title
mutation {
  addBook(title: "Clean Architecture", author: "Robert C. Martin") {
    id title
  }
}
```

A dùng argument chuỗi nên có dấu ngoặc kép. B khai báo biến `$id` trước khi dùng và gửi giá trị riêng, không nối chuỗi từ đầu vào. C trả object Book nên phải có tập chọn con. Không tuyên bố các thao tác mở rộng đã được API Book hiện tại thực thi.

## Giới hạn và đối chiếu

Regex chỉ tìm đoạn books, không kiểm tra toàn bộ tài liệu; có thể bỏ qua root lạ và ngoặc ngoài bị thiếu. Đây là hạn chế được giữ theo phần 2 để thấy vì sao cần parser/thư viện thật. Phần EduSubmit dùng parser đệ quy cho BT2, không thay đổi kết quả bài Book.

| Yêu cầu | Trạng thái |
|---|---|
| 8 bước mã nguồn, server và HttpClient | Đã triển khai và build/chạy thật |
| 3 truy vấn, 3 kết quả | Đạt, có log |
| requests.http ≥6 ca | 13 ca, đã đối chiếu HTTP và JSON |
| Phá thử ≥4 dòng | 6 dòng, có dự đoán/kết quả/giải thích |
| PI 4.2 viết tay A/B/C | Đã nhận ảnh trong chat; cần soát khóa JSON id và lưu tệp ảnh vào workspace |
| Ảnh kết quả chạy | Đã xem đủ 3 ảnh trong chat; **chờ lưu tệp vào workspace** |
| Nộp trước 12h, cùng PR EduSubmit | **Chưa có PR; không xác nhận đã nộp** |
