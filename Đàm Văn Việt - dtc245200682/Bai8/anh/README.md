# Ảnh minh chứng Bài 8

**Sinh viên:** Đàm Văn Việt — dtc245200682.

Thư mục có **20 ảnh**. Nhấn tên ảnh trong bảng để mở tệp gốc; phần bên dưới hiển thị ảnh kèm chú thích. Đối chiếu kết quả và giải thích trong [báo cáo thực hành](../README.md).

| Nhóm | Ảnh | Nội dung |
|---|---|---|
| Chạy hệ thống | [B1](B1.png) | Hai tiến trình OpsDemo và phản hồi HTTP 200. |
| Chạy hệ thống | [B2](B2.png) | Hai container healthy và cấu hình docker-compose. |
| Chịu lỗi HTTP | [B3](B3.png) | HTTP 200, elapsedMs 2726 và hai lần retry. |
| Chạy hệ thống | [B4](B4.png) | Bốn container EduSubmit, health và cổng. |
| Máy khách | [B5](B5.png) | SignalR nhận điểm và Connections RabbitMQ có MSSV. |
| HTTP | [B6](B6.png) | REST Client: bài 68201, Graded, score 8. |
| BT4 | [B7](B7.png) | Analytics nhận sự kiện và có binding riêng. |
| Bước bổ sung | [O1](O1.png) | Build, solution và StudentInfo. |
| Bước bổ sung | [O4](O4.png) | Ba phép đo ưu tiên cấu hình. |
| Bước bổ sung | [O5](O5.png) | Liveness/readiness khi Backend dừng và phục hồi. |
| Bước bổ sung | [O7](O7.png) | Dockerfile nhiều giai đoạn và dung lượng image. |
| Bước bổ sung | [O11](O11.png) | Dừng êm, kill và thống kê RAM. |
| Bước bổ sung | [E3](E3.png) | Dockerfile, image và .env của EduSubmit. |
| PT1 | [PT1a](PT1a.png), [PT1b](PT1b.png) | So sánh POST không key và có key. |
| PT2 | [PT2a](PT2a.png), [PT2b](PT2b.png) | Ba bài nằm chờ khi worker tắt, được chấm sau khi bật lại. |
| PT3 | [PT3a](PT3a.png), [PT3b](PT3b.png) | Broker dừng và kết quả sau phục hồi. |
| PT4 | [PT4](PT4.png) | Sai localhost, lỗi kết nối, worker thoát và cấu hình được khôi phục. |

Đồng hồ máy dùng UTC+7; log container dùng UTC. Mã bài, thời gian và hostname cần đối chiếu trong đúng lượt chạy. O4, O11 và PT4 có hiển thị dữ liệu đọc từ transcript, được ghi rõ trên ảnh. B3 đang dùng bản chụp lại đã kiểm tra nội dung.

Danh sách checksum: [screenshot-manifest.json](../evidence/screenshot-manifest.json). Biên bản xem từng ảnh: [image-review.json](../evidence/image-review.json).

<!-- GALLERY:START -->

## B1

Hai tiến trình OpsDemo: BackendWorker và WebApi; GET /api/status trả HTTP 200.

![B1](B1.png)

## B2

Hai container OpsDemo healthy; RunMode là docker-compose.

![B2](B2.png)

## B3

Backend trả lỗi hai lần; WebApi retry và trả HTTP 200 với elapsedMs=2726.

![B3](B3.png)

## B4

Bốn container EduSubmit, ba health check thành công và các cổng đã publish.

![B4](B4.png)

## B5

Máy khách nhận điểm bài 68210 qua SignalR; RabbitMQ có tên kết nối và node mang MSSV.

![B5](B5.png)

## B6

VS Code REST Client: bài 68201 trả HTTP 200, Graded, score 8, đúng studentId.

![B6](B6.png)

## B7

BT4: Analytics nhận received/graded cho bài 68209 và có binding riêng.

![B7](B7.png)

## O1

Build solution thành công; xem hai project và thông tin StudentInfo.

![O1](O1.png)

## O4

Ba lượt chạy xác nhận ưu tiên appsettings, biến môi trường và dòng lệnh.

![O4](O4.png)

## O5

Backend tắt: liveness 200, readiness 503; sau start, readiness trở lại 200.

![O5](O5.png)

## O7

Dockerfile hai giai đoạn, health probe và danh sách image OpsDemo.

![O7](O7.png)

## O11

Transcript stop/kill: exit 0 và 137; số đo bộ nhớ Backend và WebApi.

![O11](O11.png)

## E3

Các Dockerfile/image EduSubmit và cấu hình MSSV, cổng trong .env.

![E3](E3.png)

## PT1a

Không có key: job 68201 tạo task #1 và #2, tổng task từ 0 lên 2.

![PT1a](PT1a.png)

## PT1b

Có key: job 68202 dùng task #3, replay=true, tổng task từ 2 lên 3.

![PT1b](PT1b.png)

## PT2a

Worker tắt: queue Ready=3; máy khách hết thời gian chờ thông báo.

![PT2a](PT2a.png)

## PT2b

Worker bật lại và chấm lần lượt các bài 68204, 68205, 68206.

![PT2b](PT2b.png)

## PT3a

RabbitMQ tắt: POST trả 503 nhưng /health vẫn trả 200.

![PT3a](PT3a.png)

## PT3b

RabbitMQ phục hồi: máy khách nhận score 8 cho bài 68208.

![PT3b](PT3b.png)

## PT4

Transcript cấu hình localhost, worker Exited (139), Connection refused và trả lại rabbitmq.

![PT4](PT4.png)

<!-- GALLERY:END -->
