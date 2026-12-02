# Bài 4 – Thực hành REST và GraphQL

**Sinh viên:** Đàm Văn Việt  
**MSSV:** dtc245200682  
**GitHub:** Viet0810  
**Email:** dtc245200682@ictu.edu.vn  
**Ngày thực hành:** 02/12/2026

## Nội dung bài làm

| Phần | Sản phẩm |
|---|---|
| [BookGraphql](BookGraphql/README.md) | API, client chạy 3 truy vấn, requests.http, bảng phá thử, ảnh kết quả và bài viết tay PI 4.2. |
| [EduSubmit](EduSubmit/README.md) | API với SimpleGraphqlExecutor, client cho hai màn hình, submissionCount, so sánh byte, 8 ca phá thử và BT1–BT4. |

```text
Bai4/
├── BookGraphql/             # API, client, requests.http, README, ảnh
├── EduSubmit/               # API, client, requests.http, README
├── Shared/GraphqlHttp.cs    # mã gửi request và đọc phản hồi dùng chung
├── exercises/              # truy vấn PI 4.2, ảnh viết tay và SDL BT4
├── evidence/               # log build, chạy và kiểm thử
└── verify.py               # kiểm thử tự động
```

## Điều kiện chạy

- .NET SDK 10; đã kiểm chứng bằng SDK 10.0.403.
- Python 3.10+ nếu chạy kiểm thử tự động; không cần cài thêm thư viện Python.
- VS Code và REST Client nếu gửi request bằng tệp .http.
- Giữ thư mục Shared khi sao chép bài vì cả hai client tham chiếu mã trong thư mục này.
- Cổng 5200 cho BookGraphql, 5000 cho EduSubmit. Dừng ứng dụng khác nếu trùng cổng.

## Build và chạy

Mở PowerShell tại thư mục Bai4:

```powershell
dotnet build BookGraphql/BookGraphql.slnx
dotnet build EduSubmit/GraphqlSubmissionSystem.slnx
```

BookGraphql, chạy máy chủ và máy khách ở hai terminal:

```powershell
# Terminal 1
dotnet run --project BookGraphql/src/BookGraphql.Api --no-launch-profile --urls http://localhost:5200
# Terminal 2
dotnet run --project BookGraphql/src/BookGraphql.Client -- http://localhost:5200
```

EduSubmit, chạy máy chủ và máy khách ở hai terminal:

```powershell
# Terminal 1
dotnet run --project EduSubmit/src/Submission.GraphqlApi --no-launch-profile --urls http://localhost:5000
# Terminal 2
dotnet run --project EduSubmit/src/Submission.GraphqlClient -- http://localhost:5000
```

Hai client tự thoát sau khi chạy. Exit 0 khi kết quả đúng, gồm cả ca lỗi chủ động price/score; exit 1 khi có lỗi ngoài dự kiến như mất kết nối, timeout hoặc phản hồi sai.

## Kiểm thử và kết quả

```powershell
# Dừng các API đang chạy ở cổng 5200/5000 trước khi kiểm thử
python verify.py
# Hoặc dùng cổng khác nếu đang giữ API để xem kết quả
python verify.py --book-port 15200 --edu-port 15000
```

Kết quả chạy ngày 02/12/2026:

| Nội dung | Kết quả |
|---|---|
| Build hai solution, tổng 4 project | 0 cảnh báo, 0 lỗi |
| BookGraphql | 2 truy vấn thành công và 1 truy vấn lỗi price 400 |
| EduSubmit | 2 màn hình thành công và 1 truy vấn lỗi score 400 |
| requests.http | Book 13 ca, Edu 21 ca; đúng 34/34 mã HTTP mong đợi |
| Kiểm thử tự động | Đạt 145 điều kiện kiểm tra, không có lỗi |
| Ảnh minh chứng | 3 ảnh terminal Book và 1 ảnh viết tay, đã chèn trong README BookGraphql |

Xem [tổng hợp kiểm thử](evidence/verification-results.txt), [request/response thực tế](evidence/results.json), [log client Book](evidence/client-book.txt) và [log client Edu](evidence/client-edu.txt). Các ca mô phỏng HTTP 200 có errors, JSON hỏng và timeout được ghi riêng trong evidence.

Trước khi push, đã build và chạy lại đủ 145 kiểm tra trên bản bài nộp trong đúng thư mục sinh viên ở repo lớp. [Kết quả kiểm chứng bản nộp](evidence/submission-check/results.json) và các log cùng thư mục được lưu riêng, giữ nguyên bằng chứng lần chạy ban đầu.

## Nộp bài

Theo [thông báo Bài 4 trong README repo lớp](https://github.com/PTUDPTK23/CNTTK23E/blob/main/README.md), cập nhật ngày 02/12/2026: BookGraphql trước **12h00 ngày 02/12/2026**, EduSubmit trước **21h00 ngày 02/12/2026**, cập nhật **cùng một PR**. Hạn chót nhận bài là 12h00 ngày 05/12/2026.

- Thư mục đích: `Đàm Văn Việt - dtc245200682/Bai4/`, gồm BookGraphql, EduSubmit và các tệp dùng chung.
- Nhánh: `bai4-dtc245200682`.
- Tiêu đề PR: `Bai4 - dtc245200682 - Đàm Văn Việt`.
- Đã có lịch sử commit theo bước và .gitignore loại bin/obj.
- **Đã push và mở [PR #193](https://github.com/PTUDPTK23/CNTTK23E/pull/193)** lúc 11:09 ngày 02/12/2026 (UTC+7), chung cho cả hai phần. PR đang mở, chờ giảng viên duyệt. Chi tiết tại [GIT-STATUS.md](GIT-STATUS.md).

## Đối chiếu tiêu chí thực hành hiện hành

| Tiêu chí | Điểm tối đa | Minh chứng |
|---|---:|---|
| Chạy đúng | 3 | Hai solution build 0 lỗi; 3 kết quả BookGraphql và 2 truy vấn hợp lệ EduSubmit có log JSON. |
| Đúng cơ chế GraphQL | 3 | POST /graphql, kiểm tra query, phản hồi data/errors; submissionCount tính 2/1/0 bằng resolver. |
| Xử lý lỗi | 2 | price/score trả errors; client kiểm tra HTTP và errors trước khi dùng data; có log lỗi mạng/JSON/timeout. |
| Thí nghiệm | 1 | Book có 6 dòng phá thử, Edu có 8 ca; có dự đoán và kết quả thật. |
| Nộp đúng quy cách | 1 | Đúng thư mục Bai4; một PR #193 cho cả hai phần, tạo lúc 11:09 ngày 02/12/2026, trước mốc 12h và 21h. |

Mỗi phần BookGraphql và EduSubmit được chấm theo thang 10 điểm, tỷ lệ 50:50 theo thông báo của lớp.
