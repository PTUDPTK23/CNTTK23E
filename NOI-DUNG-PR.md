Tiêu đề: Bai7 - dtc245200682 - Đàm Văn Việt

## Nội dung

Bài thực hành pub/sub với RabbitMQ gồm PubSubDemo và EventDrivenNotificationSystem.
Publisher phát sự kiện lên topic exchange; EduSubmit chấm bài qua hàng đợi công việc,
phát submission.graded và đẩy kết quả tới nhóm SignalR của bài nộp.

Có requests.http 8 ca bắt buộc và 2 ca bổ sung, README, ảnh B1–B7 và PT1–PT4,
Analytics.Worker và nhật ký JSONL.

## Kiểm chứng

- Build .NET 10: 0 warning, 0 error.
- 40/40 kiểm tra tích hợp đạt; kết quả và log tại evidence/.
- Ảnh thực tế: 3/2/5 subscriber; client nhận SignalR; noti dừng và nhận lại hai
  sự kiện; sai routing key dẫn tới timeout; bật/tắt chống trùng.

## Giới hạn minh chứng

- PT2a chưa hiển thị Consumers=0; PT3 chưa có vùng code theo bố cục PDF.
- PT3/PT4 dùng cấu hình runtime để đổi hành vi thay cho sửa/comment source.
- Không ghi dự đoán trước các lần phá thử đã chụp.
- Chưa có README mẫu và bảng tiêu chí riêng Bài 7 để đối chiếu bổ sung.

Đây là bản nháp nội dung PR, không phải bằng chứng đã push hoặc đã tạo PR.
