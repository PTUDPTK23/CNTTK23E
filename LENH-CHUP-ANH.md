# Các lệnh chụp ảnh Bài 7

Đứng tại `D:\ptudpt\bai7`. Mỗi lệnh dịch vụ chạy ở một terminal riêng.
Docker RabbitMQ phải chạy suốt buổi. Không cần chạy lại container nếu đã bật.
Các script không tự tạo ảnh hay giả lập kết quả; chụp màn hình kết quả thật.

## Chuẩn bị một lần

Nhấn Ctrl+C trong các terminal subscriber cũ để tránh khóa file build.
Không dừng Docker. Chạy:

```powershell
cd D:\ptudpt\bai7
dotnet build .\PubSubDemo
dotnet build .\EventDrivenNotificationSystem
```

Nếu PowerShell chặn script, dùng lệnh theo mẫu:
`powershell -ExecutionPolicy Bypass -File D:\ptudpt\bai7\chay.ps1 api`.
Tất cả lệnh dưới đây có thể chạy bằng mẫu đó với tác vụ tương ứng.

## B1, B2, B3: đã lưu trong anh/

Chụp lại B2 nếu cần: chạy `order`, `user`, `all` ở ba terminal rồi `publish` ở terminal thứ tư:

```powershell
.\chay.ps1 order
.\chay.ps1 user
.\chay.ps1 all
.\chay.ps1 publish
```

Không dán cả khối vào một terminal. Kết quả lần lượt 3, 2, 5 sự kiện.
B3: RabbitMQ → Exchanges → demo.events → Bindings đủ order.*, user.*, #.

## B4: bốn terminal hệ thống nộp bài

Chạy từng lệnh ở terminal riêng, đúng thứ tự; đợi dịch vụ sẵn sàng:

```powershell
.\chay.ps1 api
.\chay.ps1 noti
.\chay.ps1 worker
.\chay.ps1 client
```

CHỤP B4.png: bốn terminal, máy khách có `SignalR: submission ... da cham xong, score=8`.
Mã bài đầu tiên sau khi API khởi động là 68201; lần sau tăng dần.

## B5: tên kết nối theo MSSV

Giữ worker và noti chạy. Mở http://localhost:15672/#/connections.
CHỤP B5.png: Grading.Worker-dtc245200682, Notification.Api-dtc245200682 và hostname.

## B6: requests.http

Giữ api, noti, worker chạy; không cần client.

```powershell
code .\EventDrivenNotificationSystem\requests.http
```

Bấm Send Request lần lượt ca 1–8. Ca 3 có tên `submit`, ca 4/5 tự lấy mã phản hồi.
Sau ca 3 đợi ít nhất 3 giây rồi gửi ca 5.
CHỤP B6.png: file bên trái, phản hồi ca 5 bên phải 200, Graded, score 8.

## PT1: wildcard

Giữ `order` chạy; mở terminal mới chạy:

```powershell
.\chay.ps1 orderhash
```

Terminal publisher:

```powershell
.\chay.ps1 pt1
```

CHỤP PT1.png: publisher, order.* không nhận sự kiện mới, order.# nhận order.created.v2.

## PT2: tắt dịch vụ thông báo

noti phải từng chạy để tạo hàng đợi và binding. Ctrl+C chỉ noti.
Giữ api và worker; gửi ca 3 hai lần trong requests.http. Đợi ít nhất 5 giây.
CHỤP PT2a.png: RabbitMQ Queues, edusubmit.notifications.submission-graded
có Ready 2 và Consumers 0, kèm terminal worker chấm hai bài.
Nếu bảng chưa cập nhật, đợi vài giây rồi Refresh.

Bật lại ở terminal noti:

```powershell
.\chay.ps1 noti
```

CHỤP PT2b.png: nhận lại hai sự kiện; hàng đợi được tiêu thụ.

## PT3: routing key sai

Ctrl+C worker đang chạy. api và noti giữ nguyên. Terminal worker chạy:

```powershell
.\chay.ps1 pt3
```

Terminal client:

```powershell
.\chay.ps1 client
```

Đợi 15 giây. CHỤP PT3.png: mở code Grading.Worker/Program.cs chỗ routingKey,
terminal có cấu hình submission.grade, worker vẫn chấm, client hết thời gian chờ.
Script dùng biến môi trường để đổi key, thay cho sửa tạm source như PDF;
cơ chế phát sai key giống nhau. Ghi rõ cách tái hiện này trong README.
Xong Ctrl+C worker sai, chạy lại `.\chay.ps1 worker` để khôi phục.

## PT4: bật/tắt chống trùng

Ở subscriber order.* bình thường, phát:

```powershell
.\chay.ps1 dup
```

CHỤP PT4a.png: một Nhan và một Bo qua trung lap cùng EventId.
Ctrl+C subscriber order.*, chạy lại ở chính terminal đó:

```powershell
.\chay.ps1 pt4b
```

Terminal publisher phát lại `.\chay.ps1 dup`.
CHỤP PT4b.png: hai dòng Nhan cùng EventId.
Script truyền --no-dedup để bỏ qua khối chống trùng, thay cho comment source trong PDF.
Xong Ctrl+C rồi `.\chay.ps1 order` để khôi phục.

## B7: cộng điểm Analytics

Giữ api, worker, noti. Mở terminal mới:

```powershell
.\chay.ps1 analytics
```

Chạy client hoặc gửi ca 3. CHỤP B7.png: nhận cả submission.received và
submission.graded, đếm đã nhận/chấm. Nếu có backlog từ lần chạy trước,
số đếm có thể lớn hơn 1; không xóa hàng đợi để làm đẹp kết quả.

## Nộp bài

Lưu ảnh vào `anh/`. Điền dự đoán và nhận xét cá nhân ở README.
Repository hiện chỉ cục bộ, chưa gắn remote/chưa push/chưa PR.
Không coi đã hoàn tất phần GitHub chỉ vì có commit trên máy.
