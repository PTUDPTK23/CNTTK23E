# EduSubmit — 8 ca thử

Các ca có cả truy vấn hợp lệ lẫn đầu vào biên. Kết quả thực tế lấy từ lần chạy API ở `http://localhost:5017` sau khi sửa parser.

| # | Ca thử | Dự đoán | Kết quả chạy thật |
|---|---|---|---|
| 1 | `query { assignments { id title isOpen } }` | HTTP 200; 3 bài tập, chỉ có ba trường đã chọn. | **PASS** — HTTP 200, trả 3 bài tập; không có `description`. |
| 2 | `query { assignments { id title dueDate submissionCount } }` | HTTP 200; `submissionCount` được tính từ lượt nộp. | **PASS** — bài 1 có `dueDate: 2026-03-15`, `submissionCount: 2`. |
| 3 | Lọc `isOpen: true`, lồng `submissions(status: "graded")`. | HTTP 200; chỉ bài đang mở và lượt nộp đã chấm. | **PASS** — trả 2 bài đang mở; bài đầu có 1 lượt `graded` của `SV002`. |
| 4 | Lọc `isOpen: false`, dùng alias `assignmentTitle: title`. | HTTP 200; một bài đã đóng, alias giữ làm tên khóa kết quả. | **PASS** — trả 1 bài `Bai tap GraphQL`, `count: 0`. |
| 5 | Yêu cầu trường `score`. | HTTP 400; lỗi nêu `score`. | **PASS** — HTTP 400, `Truong khong ho tro: score.` |
| 6 | Viết sai hoa/thường thành `Title`. | HTTP 400; tên trường phân biệt hoa/thường. | **PASS** — HTTP 400, `Truong khong ho tro: Title.` |
| 7 | Query rỗng `query { }`. | HTTP 400; báo không có trường. | **PASS** — HTTP 400, có mảng `errors`. |
| 8 | Thiếu dấu đóng trong `query { assignments { id title }`. | HTTP 400; báo thiếu `}`. | **PASS** — HTTP 400, báo truy vấn thiếu dấu đóng `}`. |

Client cũng đã chạy chế độ so sánh: REST trả 567 byte, GraphQL trả 175 byte với dữ liệu mẫu hiện tại.
