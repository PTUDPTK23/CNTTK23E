# Trạng thái Git và nộp bài

- Sinh viên: Đàm Văn Việt, dtc245200682; email Git **dtc245200682@ictu.edu.vn**.
- Đã kiểm tra tài khoản connector GitHub: **Viet0810**, ID 266242101, ngày 02/12/2026.
- Đã đọc README hiện tại của [repo lớp](https://github.com/PTUDPTK23/CNTTK23E/blob/main/README.md), không chỉ dựa vào bản lưu từ Bài 2.
- Fork đích: https://github.com/Viet0810/CNTTK23E.
- Thư mục nộp: `Đàm Văn Việt - dtc245200682/Bai4/BookGraphql/` và `Đàm Văn Việt - dtc245200682/Bai4/EduSubmit/`; có kèm Shared và báo cáo trong Bai4.
- Nhánh riêng: `bai4-dtc245200682`.
- Tiêu đề PR cần dùng: **Bai4 - dtc245200682 - Đàm Văn Việt**.
- Cùng một PR cho cả hai phần, head Viet0810:bai4-dtc245200682, base PTUDPTK23/CNTTK23E:main. Không dùng PR #109/nhánh Bài 3.
- Repo cục bộ `D:\ptudpt\bai4` ghi **≥8 commit thật** trong lúc triển khai, trước/sau từng nhóm bước; không phải một commit tổng hợp rồi tự tuyên bố có lịch sử.
- Đã xác minh cả tài khoản connector và tài khoản dùng bởi Git credential manager là **Viet0810** trước khi push; toàn bộ commit trên nhánh bài nộp có author/committer email **dtc245200682@ictu.edu.vn**.
- Đã đồng bộ main của fork lên main repo lớp và áp lịch sử bài làm vào đúng tiền tố thư mục sinh viên. Đã build/chạy lại 145 kiểm tra trên bản nộp, kết quả tại `evidence/submission-check/`.
- `.gitignore` loại bin, obj, .artifacts, PDF đề, bản trích xuất, cache và bản xuất submission.
- Đã có 3 ảnh gốc trong `BookGraphql/anh/` và ảnh viết tay `exercises/anh/viettay.jpg`; đã chèn ảnh vào README BookGraphql và đối chiếu lại các tiêu chí trong README tổng.
- **Chưa push, chưa tạo PR, chưa có link nộp.** Phần cần thực hiện tiếp là áp lịch sử commit vào đúng thư mục cá nhân trên nhánh dựa từ main repo lớp, push và mở một PR chung. Chưa xác nhận nộp đúng hạn.
- Repo cục bộ này có root là nội dung Bai4, **không push trực tiếp root này lên fork lớp**: sẽ sai cấu trúc. Phải áp nội dung dưới đúng tiền tố sinh viên trên một nhánh dựa từ main repo lớp, bảo toàn các thư mục khác.

## Kiểm tra cục bộ

```powershell
# Tại D:\ptudpt\bai4; -c chỉ áp dụng lệnh này, không thay config global
git -c safe.directory=D:/ptudpt/bai4 status --short
git -c safe.directory=D:/ptudpt/bai4 log --oneline
git -c safe.directory=D:/ptudpt/bai4 log --format="%h %an <%ae> %s"
git -c safe.directory=D:/ptudpt/bai4 ls-files
```

Lệnh `python prepare-submission.py` tạo thư mục đúng cấu trúc và ZIP trong submission từ **các file đã được Git theo dõi**. Script dừng nếu còn thay đổi chưa commit, tránh bỏ sót ảnh. ZIP là bản chuẩn bị cục bộ, không thay thế PR.

Ảnh thật và README đã hoàn thiện tại máy. Khi nộp: xuất bài đã commit → đồng bộ dữ liệu mới nhất repo lớp → áp từng commit vào đúng thư mục cá nhân → kiểm tra diff chỉ thuộc Bai4 của sinh viên và email tác giả → push nhánh riêng → mở/cập nhật **một PR**. Chỉ ghi “đã push/đã nộp” khi có bằng chứng remote/PR thực tế.

Nếu cần điền Sheet lớp, dùng URL mở thẳng thư mục trên nhánh nộp, mã hóa Unicode/khoảng trắng; không dùng trang commit hay PR cho ô “Link bài nộp”. Khi báo nộp qua GitHub thì dùng link PR. Mã commit kiểm tra ghi riêng vào cột Tag / commit.
