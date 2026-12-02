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

## Nộp bài

Theo quy định đã cung cấp: BookGraphql trước 12h, EduSubmit trước 21h, cập nhật **cùng một PR**. Ảnh quy định không ghi ngày áp dụng.

- Thư mục đích: `Đàm Văn Việt - dtc245200682/Bai4/`, gồm BookGraphql, EduSubmit và các tệp dùng chung.
- Nhánh: `bai4-dtc245200682`.
- Tiêu đề PR: `Bai4 - dtc245200682 - Đàm Văn Việt`.
- Đã có lịch sử commit theo bước và .gitignore loại bin/obj.
- **Chưa push hoặc tạo PR.** Chi tiết tại [GIT-STATUS.md](GIT-STATUS.md).
