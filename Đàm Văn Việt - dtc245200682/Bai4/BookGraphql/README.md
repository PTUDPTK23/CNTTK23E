# BookGraphql – Báo cáo thực hành

**Đàm Văn Việt – dtc245200682**  
GitHub: Viet0810 · Email: dtc245200682@ictu.edu.vn  
Ngày thực hành: 02/12/2026

## Build và chạy

Cần .NET SDK 10. Mở terminal tại Bai4 và giữ kèm thư mục Shared:

```powershell
dotnet build BookGraphql/BookGraphql.slnx
# Terminal 1: máy chủ
dotnet run --project BookGraphql/src/BookGraphql.Api --no-launch-profile --urls http://localhost:5200
# Terminal 2: máy khách
dotnet run --project BookGraphql/src/BookGraphql.Client -- http://localhost:5200
```

## Nội dung triển khai

| Hạng mục | Cài đặt trong bài |
|---|---|
| Truy vấn của client | Rút gọn id/title; đầy đủ id/title/author/year/genre; lỗi id/price. |
| Dữ liệu | Record Book và 5 cuốn sách trong BookStore; [schema.graphql](schema.graphql). |
| Điểm cuối | GET / giới thiệu dịch vụ; POST /graphql nhận JSON có khóa query. |
| Xử lý | Regex đọc trường, kiểm tra tên trường rồi ShapeBook lấy dữ liệu từ bộ nhớ. |
| Phản hồi và lỗi | 200 có data; query rỗng, sai dạng hoặc trường lạ trả 400 có errors. |

ShapeBook dùng Dictionary để chỉ xuất các khóa được hỏi. Client dùng JsonElement để đọc hai hình dạng data; kiểm tra HTTP và errors trước khi dùng dữ liệu, có xử lý lỗi mạng, JSON và timeout 5 giây. API cơ bản chỉ hỗ trợ chọn trường phẳng.

## Nhật ký 8 bước

| Bước | Việc đã làm |
|---|---|
| 1 | Tạo solution và hai project API/client; thêm .gitignore. |
| 2 | Tạo record Book, lược đồ và 5 sách mẫu. |
| 3 | Ánh xạ GET / và POST /graphql tại cổng 5200. |
| 4 | Viết ParseBookFields bằng Regex, tách và loại trường trùng. |
| 5 | Viết ExecuteQuery kiểm tra rỗng, dạng truy vấn và trường hỗ trợ. |
| 6 | Viết ShapeBook trả đúng các trường được chọn. |
| 7 | Tạo phản hồi data/errors; không xuất HasErrors ra JSON. |
| 8 | Chạy client, 13 request, phá thử; lưu log và ảnh minh chứng. |

## Kết quả chạy

Build: **0 cảnh báo, 0 lỗi**. Client hoàn thành ba truy vấn và trả exit 0:

| Truy vấn | Kết quả thật |
|---|---|
| `{ books { id title } }` | HTTP 200, 5 sách, mỗi sách đúng 2 khóa; 240 byte. |
| `{ books { id title author year genre } }` | HTTP 200, 5 sách, mỗi sách đúng 5 khóa; 533 byte. |
| `{ books { id price } }` | HTTP 400, errors chứa price; 105 byte; client in lỗi và tiếp tục thoát bình thường. |

[Log build](../evidence/build-book.txt) · [Log client](../evidence/client-book.txt) · [13 ca requests.http](requests.http)

### Ảnh minh chứng

Máy chủ cổng 5200 và kết quả truy vấn rút gọn:

![Máy chủ và truy vấn id/title trả 200](anh/Screenshot%202026-12-02%20101449.png)

Truy vấn đầy đủ trả 200 và có 5 trường của mỗi sách:

![Kết quả truy vấn đầy đủ](anh/Screenshot%202026-12-02%20101501.png)

Phần cuối truy vấn đầy đủ, lỗi price 400 và client trở về dấu nhắc:

![Lỗi price và client kết thúc bình thường](anh/Screenshot%202026-12-02%20101513.png)

## Bảng phá thử

Dự đoán ban đầu lưu trong [THIET-KE.md](../THIET-KE.md). Kết quả HTTP gốc có trong [results.json](../evidence/results.json).

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| B06: `{ books { Title } }` | 400 | 400, errors chứa Title | Tên trường phân biệt hoa thường. |
| B09: `{ book(id: 3) { title } }` | 400 | 400, báo sai dạng truy vấn | Bản cơ bản chưa hỗ trợ argument. |
| B05: query rỗng | 400 | 400, khong duoc rong | Bị từ chối ở bước kiểm tra đầu vào. |
| B08: GET /graphql | 405 | 405, Allow: POST | Chỉ ánh xạ POST. |
| B07: POST thiếu Content-Type | 415 | 415, body rỗng | ASP.NET từ chối trước executor. |
| Tắt API rồi chạy client | Báo lỗi mạng, exit 1 | Báo kết nối bị từ chối, exit 1 | Client bắt HttpRequestException; [log offline](../evidence/offline-book.txt). |

## Bài viết tay PI 4.2

Ảnh giấy có họ tên, MSSV và ba truy vấn: A lấy tên sách thể loại Web; B lấy chi tiết sách theo biến id; C thêm sách và nhận id/title.

![Bài viết tay A, B, C](../exercises/anh/viettay.jpg)

Bản truy vấn văn bản: [queries.graphql](../exercises/queries.graphql). Đây là bài theo lược đồ mở rộng trang 47, không chạy trên API BookGraphql cơ bản.

## Nộp bài

Đã nộp cùng EduSubmit trong [PR #193](https://github.com/PTUDPTK23/CNTTK23E/pull/193), tạo lúc **11:09 ngày 02/12/2026 (UTC+7)**, trước hạn 12h. PR đang mở, chờ giảng viên duyệt; xem [trạng thái Git](../GIT-STATUS.md).
