# EduSubmit GraphQL · Phần nộp trước 21h

**Đàm Văn Việt · dtc245200682 · Viet0810**  
Email: dtc245200682@ictu.edu.vn · Ngày thực hành 02/12/2026.

Theo phần 3 của đề và quy định mới: thư mục nộp `Bai4/EduSubmit`, cùng PR BookGraphql, đủ **8 ca phá thử**. Solution giữ tên `GraphqlSubmissionSystem.slnx`; hai project là Submission.GraphqlApi và Submission.GraphqlClient.

## Build và chạy

Cần .NET SDK 10. Không có NuGet ngoài framework; lưu dữ liệu RAM. Mở tại **Bai4**, giữ kèm `Shared/GraphqlHttp.cs`:

```powershell
dotnet build EduSubmit/GraphqlSubmissionSystem.slnx
# Terminal 1
dotnet run --project EduSubmit/src/Submission.GraphqlApi --no-launch-profile --urls http://localhost:5000
# Terminal 2
dotnet run --project EduSubmit/src/Submission.GraphqlClient -- http://localhost:5000
```

Nếu đang chạy API Bài 2/3 ở cổng 5000 thì dừng trước. Đổi cổng bằng --urls, đối số URL client và biến baseUrl trong requests.http cùng nhau. Client tự thoát: 0 khi demo đúng cả ca hợp lệ/lỗi chủ động; 1 khi lỗi ngoài dự kiến.

## Thiết kế · 5 câu hỏi

| Câu hỏi | Quyết định |
|---|---|
| 1. Trường cần cho từng màn hình? | SV: id,title,isOpen. GV: id,title,dueDate,submissionCount. BT1: id,title,maxPoints. BT2: title,submissions { studentCode status }. |
| 2. Kiểu và quan hệ? | Assignment có nhiều Submission; schema có 8 trường Assignment sau BT1/BT2, Submission có studentCode/status. Xem schema.graphql. |
| 3. Điểm vào? | Query.assignments tại POST /graphql. Thêm GET / và REST GET /api/assignments để so sánh cùng dữ liệu; không thêm URL riêng theo màn hình. |
| 4. Resolver? | id/title/description/isOpen/maxPoints đọc thuộc tính; dueDate định dạng yyyy-MM-dd; submissionCount đếm danh sách; submissions gọi ShapeSubmission cho từng phần tử. |
| 5. Lỗi/giới hạn? | Rỗng, sai cú pháp, trường không hỗ trợ → 400 + errors; hợp lệ → 200 + data. Giới hạn query 8192 ký tự, 8 cấp, 128 trường. Chưa có argument, variable, alias hay mutation. |

`SimpleGraphqlExecutor` tạo **một lần** trước MapPost, dùng kho EduStore.Assignments chỉ đọc. ParseSelectionSet gọi đệ quy khi gặp `{`, tạo cây Field; kiểm tra toàn bộ cây rồi mới chạy resolver. Root duy nhất được hỗ trợ là assignments. Tập chọn trùng được gộp, không tạo khóa JSON trùng hoặc làm mất trường con.

**Dictionary** biểu diễn đúng tập khóa được chọn, trường không hỏi không xuất ra. **JsonElement** cho phép client đọc data thay đổi giữa màn hình SV và GV mà không phải tạo DTO riêng từng truy vấn. `[JsonIgnore]` trên HasErrors giữ envelope chỉ có data/errors. errors trong bản học tập là mảng chuỗi; client cũng đọc được đối tượng `{message}` và kiểm tra errors kể cả HTTP 200.

So với BookGraphql: executor tách thành lớp riêng; có trường tính `submissionCount`; BT2 dùng parser đệ quy thay Regex để hiểu quan hệ Assignment → Submission.

## Nhật ký 8 bước

| Bước | Thực hiện và kết quả |
|---|---|
| 1 | Tạo solution GraphqlSubmissionSystem và hai project; build thành công. |
| 2 | 3 bài tập mẫu; lượt nộp lần lượt 2,1,0; record Assignment/Submission; BT1 bổ sung maxPoints. |
| 3 | GET /, MapPost /graphql, executor tạo một lần; GET /api/assignments cùng kho. |
| 4 | Kiểm tra rỗng, cú pháp, schema; score và Title đều 400. |
| 5 | ShapeAssignment, dueDate và submissionCount; thêm BT2 ShapeSubmission. |
| 6 | Client hai màn hình + lỗi score, kiểm tra errors; xử lý lỗi mạng/HTTP/JSON/timeout. |
| 7 | Đo byte response thật và BT3 10 lần mỗi loại sau warm-up. |
| 8 | 21 request có kết quả mong đợi, bảng 8 ca bên dưới, README và log; Git cục bộ ≥8 commit, chưa PR. |

Sau khi nhận ảnh quy định bổ sung đã chuyển thư mục GraphqlSubmissionSystem thành EduSubmit; tên solution không đổi.

## Kết quả chạy và đo byte

Kiểm chứng **02/12/2026 10:10, UTC+7**: 0 Warning(s), 0 Error(s). [Log client thật](../evidence/client-edu.txt), [build](../evidence/build-edu.txt), [HTTP request/response](../evidence/results.json).

| Màn hình/ca | HTTP | Kết quả |
|---|---:|---|
| SV | 200 | 3 bài, chỉ id/title/isOpen, isOpen lần lượt true,true,false |
| GV | 200 | chỉ id/title/dueDate/submissionCount, count 2,1,0; ngày đúng yyyy-MM-dd |
| Sai score | 400 | data=null, `Truong khong ho tro: score. Kieu Assignment.` |
| BT1 | 200 | maxPoints 10,10,20; chỉ xuất id/title/maxPoints |
| BT2 | 200 | title + submissions, con chỉ studentCode/status; bài 3 danh sách rỗng |

Đo **toàn bộ body phản hồi UTF-8**, gồm envelope data/errors của GraphQL, không gồm HTTP header, request body hoặc chi phí kết nối:

| Cách đọc danh sách | Byte/response |
|---|---:|
| REST GET /api/assignments, đủ thuộc tính và submissions | 639 |
| GraphQL POST /graphql, id/title/isOpen | 189 |
| Giảm | 70,42% |

Đây là cùng kho dữ liệu 3 bài, không so API từ bài khác. REST không xuất submissionCount vì đó là trường resolver; REST có danh sách submissions để client tự đếm. Các trường MaxPoints, dữ liệu mô tả và envelope làm số byte khác 596/207 trong PDF.

### BT3 · 10 lần REST và GraphQL

Client warm-up một lần mỗi đường, sau đó gọi tuần tự 10 lần REST rồi 10 lần GraphQL chỉ id/title, Stopwatch bao cả HTTP và đọc body.

| Loại | Tổng body byte | Tổng thời gian lần chạy lưu log |
|---|---:|---:|
| REST, 10 lần | 6390 | 10,661 ms |
| GraphQL id/title, 10 lần | 1460 | 8,143 ms |

GraphQL nhẹ hơn khoảng 4,38 lần ở trường hợp này. Thời gian nhỏ, trên localhost và chỉ một lần benchmark; không suy ra luôn nhanh hơn REST. Parser tốn CPU, mạng thật còn chịu RTT, băng thông, TLS và tải máy chủ.

## Phá thử · đủ 8 ca theo quy định mới

Các dự đoán cốt lõi được ghi trong [THIET-KE](../THIET-KE.md) trước triển khai. Toàn bộ ca có trong [requests.http](requests.http) và đã gửi thật bằng verify.py; kết quả gốc trong results.json.

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| E07 `{ assignments { Title } }` | 400 | 400, errors chứa Title | Tên trường phân biệt hoa thường. |
| E12 `{ assignments { title submissions { studentCode status } } }` | 200 sau BT2 | 200, đúng trường con studentCode/status | Parser đệ quy đã cài BT2; khác Regex bản cơ bản vốn trả 400. |
| E14 `{ assignment(id: 1) { title } }` | 400 | 400, báo cần tên trường tại vị trí dấu `(`, chưa hỗ trợ argument | Query.assignment/argument chưa cài, không phải lỗi thiếu bài ID 1. |
| E15 `{ assignments { id id title } }` | 200, id một lần | 200, mỗi bài chỉ id/title | Merge gộp trường trùng trước khi shape. |
| E16 `query { banana { id } assignments { id } }` | 400 với parser BT2 | 400, `Truong goc khong ho tro: banana...` | Kiểm tra cả tài liệu, không bỏ qua banana như Regex trong PDF. |
| E08 POST thiếu Content-Type | 415 | 415, body rỗng | Model binding từ chối trước executor, không bảo đảm errors JSON. |
| E09 GET /graphql | 405 | 405, Allow: POST | Chỉ ánh xạ MapPost. |
| E10 body `{ "q": "..." }` | 400, query null | 400, `Truy van GraphQL khong duoc rong.` | Sai tên thuộc tính JSON, Query nhận null. |

Ca lồng E12 dùng thêm studentCode theo BT2. Bản mở rộng cố ý trả 200 thay cho 400 của bản Regex cơ bản trang 60.

Các ca bổ sung đã kiểm tra: score ở Assignment và Submission đều 400; thiếu ngoặc cuối 400; scalar có con 400; submissions không có con 400; tập chọn rỗng 400; hai root assignments gộp đúng trường; comment, dấu phẩy và query có tên hoạt động; vượt giới hạn độ dài, độ sâu, số trường trả 400. Tắt API rồi chạy client trả exit 1 và [thông báo lỗi kết nối](../evidence/offline-edu.txt), không sập do exception chưa bắt.

## BT1–BT4

1. **maxPoints:** thêm record, dữ liệu 10/10/20, SupportedAssignmentFields và switch; E11 và client đã kiểm chứng.
2. **Lồng:** GraphqlParser.ParseSelectionSet gọi lại chính nó; ShapeAssignment gọi ShapeSubmission. E12 kiểm tra khóa/giá trị, E13 kiểm tra lỗi schema con, E21 kiểm tra gộp cây trùng.
3. **Hiệu năng:** đã cài benchmark trong client và lưu số đo ở trên.
4. **SDL dashboard GV:** [exercises/dashboard.graphql](../exercises/dashboard.graphql). Đây là thiết kế trên giấy, **không phải endpoint đã triển khai**:

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!
  lateStudents: [Student!]!
}
type Student { code: String! fullName: String! }
type Query { dashboard(courseId: ID!): [Assignment!]! }
```

`gradedRate = số lượt graded / tổng lượt`, trả 0 khi chưa có lượt để tránh chia 0; giá trị trong [0,1]. `lateStudents` cần danh sách đăng ký lớp, dueDate/múi giờ và thời điểm nộp; sau hạn, chọn SV chưa nộp hoặc nộp muộn, gộp theo mã SV. Kho mẫu hiện không đủ các dữ liệu này nên chưa thể tính danh sách trễ hạn thực tế.

Truy vấn đề xuất: `query { dashboard(courseId: "PTUDPT") { title submissionCount gradedRate lateStudents { code fullName } } }`.

## Chọn REST hay GraphQL và đối chiếu

EduSubmit giữ REST cho tạo lượt nộp, tải tệp và tài nguyên cần cache HTTP; dùng GraphQL cho màn hình danh sách/dashboard có hình dạng khác nhau, dùng SignalR cho push trạng thái. Không cần thay toàn bộ REST. Phần này chỉ dựng API đọc và đo byte; không tuyên bố đã ghép lại SignalR Bài 3 hoặc cài mutation trong LoiGiai.

| Yêu cầu | Trạng thái |
|---|---|
| Đủ 8 bước, SimpleGraphqlExecutor.cs, POST /graphql | Đạt về mã nguồn và chạy thật |
| submissionCount do resolver tính | Đạt 2,1,0 |
| Client 2 truy vấn hợp lệ + 1 lỗi | Đạt, không sập |
| Byte REST/GraphQL | Đã đo 639/189 |
| 8 ca phá thử | Có bảng 8 dòng và log gốc |
| BT1 bắt buộc; BT2–BT4 cuối chương | Đã làm, phân biệt phần chạy và phần thiết kế |
| Nộp thư mục EduSubmit, trước 21h, cùng PR | Đúng cấu trúc cục bộ; **chưa push/PR**, chưa xác nhận nộp đúng hạn |

Parser là tập con học tập, không hỗ trợ toàn bộ GraphQL. Chưa có xác thực, phân trang, rate limit, CSDL hay DataLoader. Xem giải thích và 7 câu ôn tập ở [README tổng](../README.md).
