# Ảnh minh chứng cần bổ sung

Chưa có ảnh đạt yêu cầu: desktop hiện trả màn hình đen, không dùng ảnh đen hay dựng ảnh từ log.

Cần CD1.png, CD2.png, PT1.png, PT2.png, PT3a.png, PT3b.png, PT4a.png, PT4b.png.
Ảnh phải chụp toàn cửa sổ, góc vuông, đọc rõ thao tác + kết quả + đường dẫn MSSV + commit ngắn, mỗi ảnh ≤1 MB.

Mở desktop bình thường và PowerShell, chạy `../scripts/Capture-Resubmission.ps1` từ thư mục Bai6.
Sau khi đủ ảnh, nhúng vào cột Ảnh bằng `![PT1](anh/PT1.png)` và chuyển PR từ Draft sang Ready.
Log chạy thật nằm trong `../evidence/resubmission/`, với `screenshotCaptured=false` khi chưa chụp.
