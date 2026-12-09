# Git và hồ sơ nộp Bài 5

- Sinh viên: Đàm Văn Việt, dtc245200682.
- Email author và committer: dtc245200682@ictu.edu.vn.
- Đã kiểm tra tài khoản connector GitHub và Git credential: **Viet0810**, ID 266242101, ngày 09/12/2026. Không lưu credential trong bài.
- Đã đọc README hiện tại của repo lớp PTUDPTK23/CNTTK23E và trang 63 của đề Bài 5.
- Nhánh nộp: `bai5-dtc245200682` trên fork `Viet0810/CNTTK23E`.
- Đường dẫn bài: `Đàm Văn Việt - dtc245200682/Bai5/`.
- Tiêu đề PR: `Bai5 - dtc245200682 - Đàm Văn Việt`, base `PTUDPTK23/CNTTK23E:main`.
- Repo làm việc `D:\ptudpt\bai5` có root là nội dung bài. Không push trực tiếp root này lên repo lớp; cần áp lịch sử dưới đúng tiền tố thư mục sinh viên.
- Đã có hơn tám commit thực tế theo từng chặng; không ghi lùi thời gian commit. `.gitignore` loại bin/obj, cache, PDF đề và thư mục chuẩn bị nộp.
- Hiện đang chuẩn bị bản nộp dựa trên main của lớp tại `.submission`. Chưa ghi nhận đã push hoặc mở PR cho đến khi có phản hồi xác nhận từ GitHub.

Kiểm tra bản làm việc:

```powershell
git -c safe.directory=D:/ptudpt/bai5 status --short
git -c safe.directory=D:/ptudpt/bai5 log --oneline
git -c safe.directory=D:/ptudpt/bai5 log --format="%h %an <%ae> %s"
```

Mã commit ở repo nguồn có thể khác mã trên nhánh nộp do áp lịch sử vào thư mục con trên main của repo lớp. Khi điền cột Tag / commit phải dùng mã đã kiểm tra trên **nhánh nộp**.
