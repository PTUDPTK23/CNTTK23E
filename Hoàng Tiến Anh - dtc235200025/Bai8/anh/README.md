# Ảnh nộp Bài 8 — dtc235200025

Đã chụp **14 ảnh màn hình thật**, độ phân giải **1920 × 1080**, ngày **30/12/2026**. Ảnh giữ nguyên màn hình Windows và đồng hồ trên taskbar; kết quả lấy từ các chương trình đang chạy, REST Client và RabbitMQ Management.

| Ảnh | Nội dung thực tế |
|---|---|
| [B1.png](B1.png) | Hai terminal chạy trực tiếp WebApi/BackendWorker; REST Client trả 200, cùng tên máy ADMIN-PC. |
| [B2.png](B2.png) | Hai container OpsDemo healthy; cấu hình docker-compose và URL backendworker:8080. |
| [B3.png](B3.png) | HTTP 200 sau 1730 ms; log hai lần retry HTTP 503 mang MSSV. |
| [B4.png](B4.png) | Lệnh docker compose ps, bốn container EduSubmit, ba healthy và các cổng công khai. |
| [B5.png](B5.png) | Client nhận điểm bài 2501 qua SignalR; Connections có tên worker/API và node mang MSSV. |
| [B6.png](B6.png) | requests.http và phản hồi 200 Graded của submission 2502, score=8. |
| [PT1a.png](PT1a.png) | Job 2501 không khóa: hai task 1, 2; phản hồi POST 201. |
| [PT1b.png](PT1b.png) | Job 2502 có khóa: chỉ thêm task 3, phản hồi 200 và replay=true. |
| [PT2a.png](PT2a.png) | Client hết thời gian chờ bài 2506; queue Ready=3, Consumers=0. |
| [PT2b.png](PT2b.png) | Worker bật lại, chấm lần lượt các bài 2506–2508. |
| [PT3a.png](PT3a.png) | RabbitMQ Exited, POST trả 500 trong khi health vẫn 200 Healthy. |
| [PT3b.png](PT3b.png) | Sau khi broker bật lại, bài 2510 nhận score=8 qua SignalR. |
| [PT4.png](PT4.png) | Dòng cấu hình localhost, worker Exited (139), BrokerUnreachableException/Connection refused. |
| [B7.png](B7.png) | Analytics nhận hai sự kiện của bài 2511; Bindings có queue Analytics và hai routing key. |

Ở PT1a/PT1b, bên trái là JSON thật lấy từ GET `/api/tasks`, lưu ra tệp để đặt cạnh phản hồi POST trong REST Client. Ở PT3a, bên trái là phản hồi HTTP thật của `/health`, bên phải là phản hồi lỗi POST trong REST Client.

Sau PT4 đã đổi lại `RabbitMq__HostName: rabbitmq` và kiểm tra worker chạy lại. Khi chụp xong đã dừng các container thực hành. Không cần tự chụp lại hoặc đổi tên các ảnh trên.
