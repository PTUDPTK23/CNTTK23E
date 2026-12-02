# Bài 4 · REST và GraphQL

**Đàm Văn Việt · dtc245200682 · GitHub Viet0810**  
Email: dtc245200682@ictu.edu.vn · Thực hành ngày 02/12/2026.

Bài gồm **BookGraphql** và **EduSubmit**, theo `Bai4_REST-va-GraphQL.pdf` (68 trang) và [quy định bổ sung từ ảnh](QUY-DINH-NOP-BAI.md). Quy định mới yêu cầu thư mục `Bai4/BookGraphql` trước **12h**, `Bai4/EduSubmit` trước **21h**, dùng **cùng một PR**; ảnh không ghi ngày áp dụng. Tên solution phần hai vẫn là `GraphqlSubmissionSystem.slnx`.

**Trạng thái:** đã chuẩn bị mã nguồn, request, README, kết quả kiểm thử, 3 ảnh terminal Book và ảnh viết tay PI 4.2. Các ảnh gốc đã được lưu và chèn vào [README BookGraphql](BookGraphql/README.md). **Còn push nhánh và tạo một PR chung để nộp GitHub.** Chưa coi bài đã nộp hay hoàn tất tiêu chí Git & PR. Xem [đối chiếu tiêu chí bên dưới](#đối-chiếu-thang-điểm-trang-64-và-quy-định-mới) và [trạng thái Git](GIT-STATUS.md).

## Điều kiện và cấu trúc

- .NET SDK **10**; kiểm chứng bằng **10.0.403**. Không cần gói NuGet ngoài framework có sẵn.
- Python **3.10+** cho kiểm thử tự động; chạy thật bằng **3.13**. Chỉ dùng thư viện chuẩn.
- VS Code + REST Client để gửi `.http` thủ công; không bắt buộc cho chạy console.
- API Book cổng **5200**, Edu cổng **5000**. Dừng API các bài trước nếu trùng cổng.
- Dữ liệu mẫu trong RAM, cố định, không có CSDL. Ngày hạn và `isOpen` lấy theo dữ liệu bài giảng, không tự tính theo ngày máy.

```text
Bai4/
├── BookGraphql/                  # solution BookGraphql, API + client, README, requests.http
├── EduSubmit/                    # solution GraphqlSubmissionSystem, API + client, README, requests.http
├── Shared/GraphqlHttp.cs          # mã HttpClient dùng chung, được link vào hai project
├── exercises/                    # PI 4.2 và thiết kế BT4
├── verify.py                     # build + API/client thật + kiểm tra các ca lỗi
├── evidence/                     # log gốc, toàn bộ HTTP request/response, số đo
├── THIET-KE.md                   # thiết kế/dự đoán ghi trước triển khai ở commit B1
├── HUONG-DAN-CHUP-ANH.md
└── prepare-submission.py          # xuất thư mục nộp đúng cấu trúc, không bin/obj
```

Giữ thư mục `Shared` khi sao chép bài: cả hai client tham chiếu `../../../Shared/GraphqlHttp.cs`. Các solution độc lập, build tại `Bai4` bằng:

```powershell
dotnet build BookGraphql/BookGraphql.slnx
dotnet build EduSubmit/GraphqlSubmissionSystem.slnx
```

Mở lần lượt các terminal tại `Bai4`:

```powershell
# Book, terminal máy chủ
dotnet run --project BookGraphql/src/BookGraphql.Api --no-launch-profile --urls http://localhost:5200
# Book, terminal máy khách
dotnet run --project BookGraphql/src/BookGraphql.Client -- http://localhost:5200

# EduSubmit, terminal máy chủ khác
dotnet run --project EduSubmit/src/Submission.GraphqlApi --no-launch-profile --urls http://localhost:5000
# EduSubmit, terminal máy khách khác
dotnet run --project EduSubmit/src/Submission.GraphqlClient -- http://localhost:5000
```

Client tự thoát, không cần Enter. Exit **0** khi các truy vấn hợp lệ thành công và truy vấn lỗi dự kiến trả đúng lỗi `400`; exit **1** khi mất kết nối, timeout, cấu hình sai, phản hồi sai hoặc kết quả ngoài dự kiến. Lỗi `price`/`score` trong luồng demo là chủ động, không làm chương trình sập.

## Thiết kế, luồng và giao thức

Thiết kế 5 câu hỏi, nhật ký 8 bước và bảng phá thử nằm trong README từng phần:

- [BookGraphql: 3 truy vấn, 13 request, ≥4 thí nghiệm, PI 4.2](BookGraphql/README.md).
- [EduSubmit: 2 màn hình, submissionCount, 21 request, 8 ca phá thử, BT1–BT4](EduSubmit/README.md).

Luồng chung: **HttpClient → POST /graphql `{query}` → phân tích → kiểm tra lược đồ → resolver → `{data, errors}` → client kiểm tra HTTP, errors rồi data**. Đây là yêu cầu–phản hồi qua HTTP/JSON; không dùng SignalR hoặc subscription trong Bài 4.

Book giữ Regex phần 2 của đề; Edu dùng parser đệ quy để làm BT2. Tên trường phân biệt hoa thường. `GraphqlResponse.HasErrors` có `[JsonIgnore]`, không lộ ra JSON. Thành công trả `200` với data và errors=null; lỗi executor trả `400` với data=null và mảng errors kiểu chuỗi. Lỗi HTTP model binding như thiếu Content-Type, JSON hỏng có thể không có phong bì GraphQL. Client xử lý được lỗi dạng chuỗi lẫn đối tượng `{message}`, đọc cả errors trong HTTP 200 và không dùng DTO cố định cho data.

**Dictionary:** chỉ thêm khóa máy khách chọn, nên trường không hỏi hoàn toàn vắng trong JSON, không phải có giá trị null. **JsonElement:** đọc cấu trúc data thay đổi theo từng truy vấn; sử dụng khi JsonDocument còn tồn tại, không giữ tham chiếu sau Dispose.

## Kết quả kiểm thử thực tế

```powershell
# Tại Bai4; mặc định kiểm thử cổng 5200/5000, cần dừng API thủ công trước
python verify.py
# Khi đang mở API để chụp hình, dùng hai cổng khác
python verify.py --book-port 15200 --edu-port 15000
```

Script kiểm tra cổng trước khi chạy, tự build, mở/tắt đúng các tiến trình nó tạo, chạy từng request trong **chính hai file `.http`** và đối chiếu status, khóa JSON, số lượng phần tử, giá trị resolver. Nếu cổng bận, script báo lỗi và không tắt ứng dụng khác.

Lần chạy sau khi chuyển thư mục sang EduSubmit: bắt đầu **10:10:39 ngày 02/12/2026, UTC+7**. **145 kiểm tra đạt**, failure=null, cả hai solution **0 Warning(s), 0 Error(s)**. Nguồn đối chiếu:

| Nội dung | Bằng chứng |
|---|---|
| Build 4 project | [Book](evidence/build-book.txt), [Edu](evidence/build-edu.txt) |
| Toàn bộ 34 request + 5 ca parser bổ sung | [results.json](evidence/results.json), có request, status, header, body và byte thật |
| Tóm tắt 145 điều kiện kiểm tra | [verification-results.txt](evidence/verification-results.txt) |
| Client Book: 2 khóa → 5 khóa → lỗi price | [client-book.txt](evidence/client-book.txt) |
| Client Edu, BT1, BT2, byte và BT3 | [client-edu.txt](evidence/client-edu.txt) |
| API tắt, cả hai client thoát 1 | [Book](evidence/offline-book.txt), [Edu](evidence/offline-edu.txt) |
| HTTP 200 có errors kiểu đối tượng | [client-errors-http200.txt](evidence/client-errors-http200.txt) |
| HTTP 502 HTML, JSON scalar, thiếu data/errors | [HTML](evidence/client-malformed-json.txt), [scalar](evidence/client-scalar-json.txt), [thiếu phong bì](evidence/client-missing-envelope.txt) |
| Timeout 5 giây | [client-timeout.txt](evidence/client-timeout.txt) |

Các lỗi phản hồi đặc biệt dùng HTTP server giả lập có kiểm soát trong verify.py; **không** ghi nhận chúng là phản hồi của API thật. Các request `.http` và luồng client chính chạy với hai API .NET thật.

Số đo Edu: REST **639 byte**, GraphQL danh sách **189 byte** cho cùng 3 bài, giảm **70,42%** toàn bộ response body UTF-8. BT3, mỗi loại 10 lần sau warm-up: REST **6.390 byte / 10,661 ms**; GraphQL `(id,title)` **1.460 byte / 8,143 ms**. Đây là số đo localhost của một lần chạy; không kết luận GraphQL luôn nhanh hơn. Không sao chép số 596/207 từ PDF vì dữ liệu và phong bì phản hồi khác.

## Ba câu hỏi đầu giờ và ôn tập

1. **Một API phục vụ màn hình 2 và 5 trường?** Có: cùng POST /graphql nhưng chọn trường khác nhau; Book client đã chứng minh. API vẫn giới hạn theo schema.
2. **Chi tiết lượt nộp cần mấy lượt gọi?** Trong ví dụ 4 tài nguyên của đề, REST gọi tuần tự 4 lượt; GraphQL có thể gộp quan hệ trong 1 truy vấn nếu schema có đủ quan hệ. Với giả định 100 ms/lượt thì khoảng 400 ms và 100 ms; đây là ước lượng của bài giảng, không phải số đo mạng ở bài này. API Edu hiện chỉ có quan hệ Assignment → Submission.
3. **Khi nào thêm GraphQL, có bỏ REST?** Nhiều màn hình cần tổ hợp dữ liệu khác nhau, cần giảm byte và lượt gọi. Edu giữ REST cho thao tác tạo/nộp, tải file, tài nguyên cần cache HTTP; GraphQL phục vụ đọc tổng hợp. SignalR Bài 3 dành cho đẩy trạng thái.
4. **Over-fetching/under-fetching?** SV cần id/title/isOpen nhưng REST gửi cả description/dueDate/submissions: thừa. Màn hình cần bài tập + SV + lượt nộp + điểm phải ghép nhiều URI: thiếu trong từng phản hồi.
5. **Vai trò schema, query, resolver?** Schema là hợp đồng trường/kiểu; query là lựa chọn của client; resolver lấy hoặc tính giá trị. Đường đi: query → parser → schema validation → resolver → JSON. Resolver tương ứng “đầu bếp nấu món” trong ví dụ quán ăn.
6. **Dấu ! và danh sách?** `String!` không null; `[Submission!]!` danh sách không null, phần tử không null, vẫn cho phép `[]`. `[String]!` danh sách bắt buộc nhưng phần tử có thể null; `[String!]` danh sách có thể null nhưng phần tử không null.
7. **N+1?** Một lần lấy N bài tập rồi mỗi bài một lần lấy submissions tạo N+1 truy vấn CSDL. DataLoader gom ID để truy vấn theo lô, thường còn 2 truy vấn trong ví dụ này. Dữ liệu RAM của bài thực hành không có truy vấn CSDL để đo N+1.
8. **Trường không hỗ trợ?** Bản học tập trả 400 + errors, không trả toàn bộ dữ liệu để client tự lọc: làm vậy sai hợp đồng và lại gây over-fetching. Edu kiểm tra cả cây trước khi resolver chạy.
9. **Di động 12 màn hình, mỗi màn 3–5 tài nguyên?** Chọn GraphQL cho truy vấn tổng hợp vì giảm lượt đi–về và tải trường thừa; cân nhắc chi phí parser, cache và vận hành.
10. **Ba cách chống truy vấn nặng?** Giới hạn độ sâu; giới hạn số trường/chi phí và số phần tử bằng phân trang; timeout và rate limit theo người dùng. Bản Edu đã cài giới hạn 8 cấp, 128 trường, 8.192 ký tự query; chưa có phân trang hay rate limit.

| Tiêu chí so sánh | REST | GraphQL |
|---|---|---|
| Điểm cuối | Theo tài nguyên | Thường một /graphql |
| Hình dạng | Máy chủ chọn | Client chọn trong schema |
| Quan hệ | Nhiều URI hoặc endpoint tổng hợp | Query lồng |
| Phiên bản | Thường /v2, hợp đồng mới | Có thể thêm trường, deprecate trường cũ |
| Cache HTTP | GET/ETag/CDN thuận lợi | POST khó dùng cache HTTP trực tiếp |
| Công cụ | curl, REST Client, OpenAPI | REST Client, GraphiQL/Nitro với thư viện thật |
| Học và vận hành | Đơn giản cho CRUD cố định | Cần schema, parser, giới hạn chi phí |

REST thuận lợi ở cache và học nhanh; GraphQL thuận lợi ở chọn trường và quan hệ màn hình. Tình huống A API tra cứu môn học công khai và C upload zip 20 MB: ưu tiên REST. B ứng dụng di động và D dashboard GV: ưu tiên GraphQL. Quyết định dựa vào nhu cầu, không chỉ tên công nghệ.

## Đối chiếu thang điểm trang 64 và quy định mới

| Hạng mục | Điểm tối đa | Đã kiểm chứng / còn thiếu |
|---|---:|---|
| Chạy được | 4 | 4 project build 0 lỗi; Book 3 kết quả; Edu 2 hình dạng + score 400; BT1 maxPoints; client không sập. |
| requests.http | 2 | Book 13 ca, Edu 21 ca; đầy đủ 7 loại bắt buộc; 34/34 status đạt, kiểm tra thêm khóa/giá trị. |
| Giải thích | 2 | 5 câu hỏi thiết kế mỗi phần; Dictionary, JsonElement, lựa chọn REST/GraphQL; ôn tập và BT4. |
| Phá thử | 1 | Book ≥4 dòng; Edu đủ 8 ca theo quy định mới, có dự đoán/kết quả/giải thích và log gốc. |
| Git & PR | 1 | Có ≥8 commit thật theo bước, đúng tên/email, ignore bin/obj. **Chưa push/chưa PR**, xem GIT-STATUS. |
| Bổ sung bắt buộc từ quy định | — | Đúng BookGraphql/EduSubmit và cùng PR dự kiến. Đã có ảnh viết tay A/B/C trong exercises/anh, chèn trong README BookGraphql. |
| Ảnh kết quả trang 40 | — | Đủ 3 ảnh gốc trong BookGraphql/anh, đã chèn vào README, thể hiện 200/200/400 và client thoát bình thường. |

Đã rà soát lại PDF và quy định bổ sung sau khi nhận các tệp ảnh. Bộ minh chứng hiện đủ nội dung tại máy; chưa xác nhận đã nộp đúng hạn vì chưa có PR. Dùng nhánh `bai4-dtc245200682`; không dùng nhánh/commit của Bài 3. Ảnh chạy EduSubmit có thể bổ sung, nhưng quy định đã cung cấp không bắt buộc ảnh riêng cho phần này; hiện có log chạy thật, byte và 8 ca phá thử.

## Giới hạn

Đây là bản học tập, không phải GraphQL engine đầy đủ. Book Regex có thể bỏ qua root lạ hoặc ngoặc thiếu bên ngoài; Edu parser khắc phục việc kiểm tra cả tài liệu và hỗ trợ lồng, nhưng chưa cài argument, variable, alias, fragment, directive, mutation, introspection hoặc subscription. Các truy vấn PI 4.2 là bài viết theo schema mở rộng, không gửi vào API cơ bản. Có errors dạng chuỗi và ID nội bộ xuất số như mẫu giáo trình; không tuyên bố tuân thủ toàn bộ đặc tả GraphQL. Dự án thật nên dùng thư viện chuyên dụng thay parser tự viết.
