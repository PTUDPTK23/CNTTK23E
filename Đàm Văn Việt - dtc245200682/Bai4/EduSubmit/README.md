# EduSubmit GraphQL – Báo cáo thực hành

**Đàm Văn Việt – dtc245200682**  
GitHub: Viet0810 · Email: dtc245200682@ictu.edu.vn  
Ngày thực hành: 02/12/2026

## Build và chạy

Cần .NET SDK 10. Mở terminal tại Bai4, giữ kèm thư mục Shared và bảo đảm cổng 5000 chưa bị ứng dụng khác sử dụng:

```powershell
dotnet build EduSubmit/GraphqlSubmissionSystem.slnx
# Terminal 1: máy chủ
dotnet run --project EduSubmit/src/Submission.GraphqlApi --no-launch-profile --urls http://localhost:5000
# Terminal 2: máy khách
dotnet run --project EduSubmit/src/Submission.GraphqlClient -- http://localhost:5000
```

## Nội dung triển khai

| Hạng mục | Cài đặt trong bài |
|---|---|
| Hai màn hình | SV: id/title/isOpen. GV: id/title/dueDate/submissionCount. |
| Dữ liệu | 3 Assignment có danh sách Submission; số lượt nộp 2/1/0; [schema.graphql](schema.graphql). |
| Điểm cuối | GET /, GET /api/assignments và POST /graphql với Query.assignments. |
| Resolver | Đọc thuộc tính, định dạng dueDate, đếm submissionCount, lấy maxPoints và chọn trường con của submissions. |
| Kiểm tra và lỗi | Query rỗng, sai cú pháp hoặc trường lạ trả 400 có errors; giới hạn 8192 ký tự, 8 cấp, 128 trường. |

SimpleGraphqlExecutor tạo một lần. Parser đệ quy đọc tập chọn lồng; kiểm tra toàn bộ cây trước khi lấy dữ liệu. Dictionary chỉ chứa khóa được chọn; client dùng JsonElement để đọc từng hình dạng data và xử lý HTTP/errors, lỗi mạng, JSON, timeout.

REST trả toàn bộ dữ liệu mẫu để so sánh byte; GraphQL dùng cùng kho dữ liệu và trả trường theo hai màn hình. API thực hành chưa cài argument, variable, alias hoặc mutation.

## Nhật ký 8 bước

| Bước | Việc đã làm |
|---|---|
| 1 | Tạo solution GraphqlSubmissionSystem, hai project API/client. |
| 2 | Tạo Assignment/Submission và 3 bài mẫu; bổ sung maxPoints. |
| 3 | Ánh xạ điểm cuối, tạo một executor dùng chung. |
| 4 | Kiểm tra query rỗng, cú pháp và trường hỗ trợ. |
| 5 | Viết resolver, submissionCount và xử lý submissions lồng. |
| 6 | Client gửi hai truy vấn hợp lệ và một truy vấn lỗi score. |
| 7 | Đo byte phản hồi; chạy benchmark 10 lần mỗi loại. |
| 8 | Chạy 21 request, ghi bảng 8 ca phá thử và lưu log. |

## Kết quả chạy

Build: **0 cảnh báo, 0 lỗi**. Client hoàn thành và trả exit 0:

| Ca | HTTP | Kết quả thật |
|---|---:|---|
| Danh sách SV | 200 | Chỉ id/title/isOpen; 3 bài, isOpen true/true/false. |
| Dashboard GV | 200 | Chỉ id/title/dueDate/submissionCount; count 2/1/0. |
| Trường score không hỗ trợ | 400 | data=null, errors chứa score; client in lỗi. |
| BT1: maxPoints | 200 | Điểm 10/10/20; chỉ id/title/maxPoints. |
| BT2: submissions lồng | 200 | Đúng studentCode/status; bài 3 có danh sách rỗng. |

[Log build](../evidence/build-edu.txt) · [Log client](../evidence/client-edu.txt) · [21 ca requests.http](requests.http) · [HTTP thực tế](../evidence/results.json)

### So sánh byte REST và GraphQL

Đo toàn bộ body UTF-8 của phản hồi cho cùng 3 bài, không tính header:

| Request | Số byte |
|---|---:|
| REST GET /api/assignments | 639 |
| GraphQL id/title/isOpen | 189 |
| Giảm | 70,42% |

### BT3: 10 lần gọi mỗi loại

Client warm-up một lần mỗi đường, sau đó gọi tuần tự và đo bằng Stopwatch. Kết quả lưu ngày 02/12/2026:

| Loại | Tổng byte | Tổng thời gian |
|---|---:|---:|
| REST, 10 lần | 6390 | 10,661 ms |
| GraphQL id/title, 10 lần | 1460 | 8,143 ms |

Đây là số đo một lần trên localhost; thời gian có thể thay đổi giữa các lần chạy.

## Bảng phá thử 8 ca

Dự đoán ban đầu lưu trong [THIET-KE.md](../THIET-KE.md); kết quả gốc trong [results.json](../evidence/results.json).

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| E07: `{ assignments { Title } }` | 400 | 400, errors chứa Title | Phân biệt hoa thường. |
| E12: `{ assignments { title submissions { studentCode status } } }` | 200 sau BT2 | 200, đúng trường con | Đã cài parser đệ quy cho BT2. |
| E14: `{ assignment(id: 1) { title } }` | 400 | 400, báo cú pháp chưa hỗ trợ | Chưa cài argument và Query.assignment. |
| E15: `{ assignments { id id title } }` | 200, id một lần | 200, mỗi bài chỉ id/title | Gộp trường trùng. |
| E16: `query { banana { id } assignments { id } }` | 400 | 400, root banana không hỗ trợ | Parser kiểm tra toàn bộ truy vấn. |
| E08: POST thiếu Content-Type | 415 | 415, body rỗng | Model binding từ chối trước executor. |
| E09: GET /graphql | 405 | 405, Allow: POST | Chỉ ánh xạ POST. |
| E10: body có khóa q thay query | 400 | 400, khong duoc rong | Query nhận null do sai tên khóa. |

Ca E12 và E16 khác bản Regex mẫu vì đã làm BT2. Khi API tắt, client báo lỗi kết nối và trả exit 1; có [log offline](../evidence/offline-edu.txt).

## Bài tập cuối chương

| Bài | Sản phẩm và kiểm chứng |
|---|---|
| BT1 – maxPoints | Đã thêm record, dữ liệu, danh sách trường hỗ trợ và resolver; E11 cùng client đã chạy. |
| BT2 – truy vấn lồng | GraphqlParser và ShapeSubmission; E12 kiểm tra dữ liệu, E13 kiểm tra trường con sai, E21 kiểm tra gộp tập chọn. |
| BT3 – đo hiệu năng | Đã cài trong client; kết quả byte và thời gian ở trên. |
| BT4 – SDL dashboard GV | [dashboard.graphql](../exercises/dashboard.graphql), có submissionCount, gradedRate và lateStudents; chỉ thiết kế, không yêu cầu cài đặt. |

BT4 quy ước gradedRate bằng số lượt graded chia tổng lượt, trả 0 khi chưa có lượt. lateStudents cần dữ liệu lớp và thời điểm nộp; chưa tính từ kho mẫu hiện tại.

## Nộp bài

Đã nộp **cùng PR BookGraphql** tại [PR #193](https://github.com/PTUDPTK23/CNTTK23E/pull/193), tạo lúc **11:09 ngày 02/12/2026 (UTC+7)**, trước hạn 21h. PR đang mở, chờ giảng viên duyệt; xem [trạng thái Git](../GIT-STATUS.md).
