# Ảnh minh chứng từ lần chạy thật

Các ảnh dưới đây chụp kết quả khi chạy hệ thống với MSSV `dtc245200287`. Tệp `.txt` cùng tên là đầu ra lệnh gốc, được mở trong Chrome để chụp PNG. `B6.png` và các ảnh `Ops-*.png` là ảnh chụp trực tiếp trang phản hồi API; `PT2a.png` và `B5-connections.png` là ảnh chụp trực tiếp RabbitMQ Management.

- `B1.png`: log hai tiến trình chạy trực tiếp và phản hồi `/api/status`.
- `B2.png`: `docker compose ps` của OpsDemo và `/api/config`.
- `B3.png`: phản hồi retry và log `Thu lai lan 1`, `Thu lai lan 2`.
- `B4.png`: bốn container EduSubmit.
- `B5.png`, `B5-connections.png`: máy khách nhận điểm và tab Connections của RabbitMQ.
- `B6.png`: phản hồi `Graded` của Notification.Api.
- `PT1a.png`, `PT1b.png`: phản hồi POST và danh sách task thực tế.
- `PT2a.png`: trang Queues, 3 tin nhắn Ready khi worker dừng.
- `PT2b.png`: log worker sau khi bật lại.
- `PT3a.png`, `PT3b.png`: phản hồi khi RabbitMQ dừng và nộp bài thành công sau khi bật lại.
- `PT4.png`: cấu hình `localhost` tạm thời và lỗi kết nối của worker.

Do kết nối tới cửa sổ VS Code không hoạt động, ảnh log là ảnh chụp tệp đầu ra thật trong Chrome. Chúng không phải ảnh chụp giao diện VS Code theo bố cục yêu cầu trong PDF.
