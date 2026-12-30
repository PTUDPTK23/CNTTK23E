# Bài 7 — Event-driven và Pub/Sub với RabbitMQ

**Sinh viên:** Dương Thị Khánh Linh · **MSSV:** `dtc245200858` · **Lớp:** CNTTK23E

Bài làm có hai solution: `PubSubDemo` và `EventDrivenNotificationSystem` (EduSubmit 7.3). Các log `.txt` trong `anh/` được lưu từ tiến trình và broker chạy thật. Các PNG bên dưới là ảnh chụp trực tiếp cửa sổ PowerShell thật đang hiển thị log đó; mình không ghép hay sửa nội dung ảnh.

## Chuẩn bị RabbitMQ

Yêu cầu .NET 10 SDK, Docker Desktop và extension REST Client trong VS Code. Trước khi dùng container, mở PowerShell và kiểm tra `docker ps -a`. Không xóa container Bài 6 hay container đang dùng cho bài khác. Nếu tên `edusubmit-rabbitmq` chưa được dùng, chạy:

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200858 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Giữ terminal RabbitMQ mở. RabbitMQ Management ở `http://localhost:15672` (guest/guest). Overview cần hiện `rabbit@rmq-dtc245200858`. Các ứng dụng C# kết nối qua `localhost:5672`; tên kết nối có MSSV. Không chạy `docker rm -f` nếu chưa xác định chắc container nào đang dùng.

## PubSubDemo

Exchange `demo.events` là topic exchange durable. Ba subscriber tạo queue riêng, tạm thời (exclusive/auto-delete), với binding `order.*`, `user.*` và `#`. Subscriber dùng manual ACK và bỏ qua EventId đã xử lý trong cùng tiến trình. Mỗi queue nhận một bản sao độc lập.

Mở ba terminal tại thư mục `Bai7/PubSubDemo`, chạy từng subscriber:

```powershell
dotnet run --project src/EventSubscriber -- order.*
dotnet run --project src/EventSubscriber -- user.*
dotnet run --project src/EventSubscriber -- '#'
```

Ở terminal thứ tư phát năm event mẫu:

```powershell
dotnet run --project src/EventPublisher
```

Kỳ vọng: `order.*` nhận 3, `user.*` nhận 2 và `#` nhận 5. Các chế độ bổ sung:

```powershell
dotnet run --project src/EventPublisher -- order.created.v2
dotnet run --project src/EventPublisher -- dup
```

Chế độ `v2` thêm một field `Priority` vào JSON nhưng giữ routing key `order.created`; để thử phân biệt `*` với `#`, dùng lệnh route thường `order.created.v2` như PT1. `dup` phát hai bản tin có cùng EventId. Để thấy chống trùng, giữ subscriber `order.*` đang chạy.

### PT1 — binding `*` và `#`

**Dự đoán (ghi trước):** `order.created.v2` có ba từ; binding `order.*` đòi đúng hai từ nên không nhận, còn `order.#` và `#` nhận.

**Kết quả thực tế:** Publisher phát `EVT-0858-61ea67` với key `order.created.v2`. Subscriber `order.*` không ghi nhận event đó; `order.#` và `#` cùng nhận một bản. Log: `anh/pt1-publisher.log`, `anh/pubsub-order-star.log`, `anh/pubsub-order-hash.log`.

**Giải thích:** `*` chỉ khớp đúng một từ giữa dấu chấm, còn `#` khớp không hoặc nhiều từ.

Ảnh thật: `anh/PT1.png`.

## EventDrivenNotificationSystem — EduSubmit 7.3

Exchange sự kiện là `edusubmit.submission.events` (topic, durable), routing key `submission.graded`. Queue công việc `edusubmit.grading.jobs` được Submission.Api và Grading.Worker chia sẻ. Queue riêng, durable của Notification.Api là `edusubmit.notifications.submission-graded`; nó chỉ được tạo/bind khi Notification.Api khởi động. Job và event đều persistent. Worker publish event xong mới ACK job.

Mở các terminal tại `Bai7/EventDrivenNotificationSystem`:

```powershell
dotnet run --project src/Submission.Api
dotnet run --project src/Notification.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Submission.RealtimeClient -- 85801
```

Submission.Api lắng nghe `http://localhost:5200`; Notification.Api lắng nghe `http://localhost:5300`. Worker có thể chạy với `dup` để phát cùng EventId hai lần:

```powershell
dotnet run --project src/Grading.Worker -- dup
```

RealtimeClient mở SignalR, đăng ký theo dõi submission ID kế tiếp rồi POST bài. Nếu đã dùng ID đó, truyền ID kế tiếp (ví dụ `85802`) trước khi chạy client. Điểm chấm dựa trên độ dài `answerText` sau Trim: dưới 12 ký tự = 3, từ 12 = 6, từ 40 = 8, từ 80 = 10.

Chạy tám request trong `EventDrivenNotificationSystem/requests.http` theo thứ tự. API cấp ID từ `85801` khi process mới khởi động. Request 5 cần chạy sau khi worker đã chấm và Notification.Api đã consume event. Request 4 chỉ phản ánh trạng thái tiếp nhận trong bộ nhớ của Submission.Api; kết quả chấm được lưu/đọc qua Notification.Api.

### PT2 — Notification.Api tắt

**Dự đoán (ghi trước):** Khởi động Notification.Api một lần để RabbitMQ tạo queue durable, rồi dừng Notification.Api. Gửi hai bài mới. Queue notification durable giữ hai event chưa giao, với Ready 2 và Consumers 0. Bật Notification.Api lại thì queue được consume và Ready trở về 0.

**Kết quả thực tế:** POST `85803` và `85804` trả 202. Khi API tắt: queue notification `Ready=2`, `Unacked=0`, `Consumers=0`. Bật lại, Notification.Api nhận cả hai event; queue về `Ready=0`, `Consumers=1`; hai GET notification đều trả 200 Graded. Log: `anh/pt2-queue-stopped.txt`, `anh/pt2-queue-resumed.txt`.

**Giải thích:** Queue durable đã được tạo trước khi tắt API nên broker giữ các event tới lúc consumer kết nối lại.

Ảnh thật: `anh/PT2a.png`, `anh/PT2b.png`.

### PT3 — sai routing key

**Dự đoán (ghi trước):** Đặt biến môi trường tạm `$env:GRADED_ROUTING_KEY="submission.grade"` trong terminal worker rồi chạy lại worker và client. Worker vẫn log publish, nhưng Notification.Api không nhận vì binding là `submission.graded`; client sẽ hết thời gian chờ. Chụp ảnh, dừng worker, xóa biến bằng `Remove-Item Env:GRADED_ROUTING_KEY`, rồi chạy lại worker với route mặc định `submission.graded`.

**Kết quả thực tế:** Worker phát event cho `85805` với key `submission.grade`; client trả timeout sau 20 giây và GET notification trả 404. Khôi phục worker mặc định `submission.graded` sau ca thử. Log: `anh/pt3-worker-wrong-route.log`, `anh/pt3-client-timeout.log`, `anh/grading-worker-restored.log`.

**Giải thích:** Queue notification bind chính xác `submission.graded`, vì vậy key sai không được định tuyến tới subscriber.

Ảnh thật: `anh/PT3.png`.

### PT4 — event trùng

**Dự đoán (ghi trước):** Với `dup`, Notification.Api lưu/gửi SignalR bản đầu, nhận ra EventId lặp ở bản thứ hai, ghi “Bo qua trung lap” và ACK. Tạm bỏ kiểm tra `_eventIds` rồi chạy lại để cùng EventId được lưu/gửi hai lần. Sau ảnh, khôi phục chống trùng và build lại.

**Kết quả thực tế:** Lượt chống trùng nhận `EVT-0858-8211c1` một lần rồi log bỏ qua lần lặp. Lượt tạm tắt dedup nhận `EVT-0858-e3fdad` hai lần. Đã khôi phục code chống trùng và build lại thành công. Log: `anh/pt4a-publisher.log`, `anh/pt4b-no-dedup-subscriber.log`, `anh/pt4b-publisher.log`.

**Giải thích:** Cùng EventId khiến subscriber bỏ bản thứ hai khi dedup bật; khi tắt kiểm tra, cả hai delivery được xử lý.

Ảnh thật: `anh/PT4a.png`, `anh/PT4b.png`.

## Giải thích kiến trúc

1. **Event và request:** Request yêu cầu một dịch vụ thực hiện việc ngay; event thông báo một việc đã xảy ra. Với bài `85801`, Submission.Api nhận POST, tạo job `85801` vào `edusubmit.grading.jobs` và trả 202. Grading.Worker lấy job, chấm điểm, phát `submission.graded` lên exchange. Worker không cần biết Notification.Api hay client nào đang lắng nghe. Notification.Api nhận bản sao qua queue riêng, lưu thông báo và gửi SignalR tới nhóm `submission:85801`.

2. **Queue riêng cho mỗi subscriber:** Mỗi queue binding nhận một bản sao event. Nếu hai dịch vụ dùng chung queue thì chúng cạnh tranh như các worker Bài 6; một message chỉ tới một consumer. Pub/sub cần queue riêng để mỗi subscriber nhận bản sao của sự kiện. Bằng chứng B2/PT1 còn chờ ảnh/log chạy thật; sau khi có, ghi số nhận của `order.*`, `user.*`, `#`, cùng việc `order.#` nhận route ba từ trong khi `order.*` không nhận.

3. **Publish rồi ACK:** Nếu worker ACK job trước khi publish event và bị dừng ở giữa, RabbitMQ xóa job trong khi notification chưa được phát. Publish trước rồi ACK làm cơ chế giao ít nhất một lần: nếu worker dừng sau publish nhưng trước ACK, job có thể được giao lại và event có thể phát lần nữa. PT4 kiểm tra EventId chống lặp ở phía nhận. Đây không phải giao đúng một lần xuyên suốt; deduplication của mẫu này chỉ nằm trong bộ nhớ tiến trình Notification.Api.

## Bảng ảnh B1–B6

| Ảnh | Nội dung/cửa sổ cần chụp | Dự đoán ghi trước | Kết quả thực tế | Giải thích |
|---|---|---|---|---|
| B1 | PowerShell chạy RabbitMQ và RabbitMQ Management Overview | Dự kiến hostname `rabbit@rmq-dtc245200858` | Broker đang chạy thật là container Bài 6, hostname hiện tại `cc51946769d0`; mình giữ nguyên container | Chưa đạt MSSV hostname; cần đổi broker sau khi xác nhận Bài 6 không còn dùng |
| B2 | Bốn cửa sổ PowerShell PubSub; hiện MSSV và log nhận | 3, 2, 5 event | Chạy thật: order 3, user 2, `#` 5; ảnh riêng B2 và log `anh/pubsub-*.log` | Mỗi subscriber nhận theo binding |
| B3 | RabbitMQ Management Exchanges, `demo.events`, ba bindings | Topic exchange có ba bindings khi subscriber chạy | RabbitMQ CLI xác nhận 3 binding; `anh/pubsub-bindings.txt` | Binding định tuyến event |
| B4 | Terminal Submission.Api, Notification.Api, Worker và RealtimeClient | POST 202, worker chấm, client nhận SignalR | Chạy thật `85802`, SignalR nhận score 8; `anh/signalr-client-run.log` | Luồng event end-to-end |
| B5 | RabbitMQ Management Queues, queue grading và notification | Queue notification độc lập với queue công việc | PT2 CLI xác nhận Ready/Consumers; `anh/pt2-queue-stopped.txt`, `anh/pt2-queue-resumed.txt` | Tách job khỏi broadcast event |
| B6 | VS Code REST Client: request 5 và response 200 Graded có score | Notification có trạng thái Graded và score | HTTP thật: 200 Graded score 8; tám ca ghi tại `anh/edusubmit-http-run.txt` | Đọc kết quả đã consume |

## Ảnh minh chứng

Đã chụp trực tiếp các cửa sổ PowerShell thật thành PNG dưới 1 MB. Ảnh có MSSV trong tiêu đề và tên sinh viên trong cửa sổ; log nguồn đi kèm trong cùng folder. B2 có bốn ảnh terminal riêng để giữ nguyên từng cửa sổ, không ghép ảnh. B1 ghi đúng trạng thái broker đang chạy nhưng cho thấy hostname hiện tại không đạt MSSV; không thay container Bài 6 để làm ảnh trông đạt.

### Ảnh chụp thật

![B1](anh/B1.png)

![B2 — order.*](anh/B2.png)

![B2 — user.*](anh/B2-user.png)

![B2 — #](anh/B2-all.png)

![B2 — publisher](anh/B2-publisher.png)

![B3](anh/B3.png)

![B4](anh/B4.png)

![B5](anh/B5.png)

![B6](anh/B6.png)

![PT1](anh/PT1.png)

![PT2a](anh/PT2a.png)

![PT2b](anh/PT2b.png)

![PT3](anh/PT3.png)

![PT4a](anh/PT4a.png)

![PT4b](anh/PT4b.png)
## Kiểm tra hiện tại

- Build cả hai solution: thành công với .NET 10; lần build cuối không có warning hoặc error.
- Chạy thật: HTTP 8 ca, SignalR với submission 85802, PubSub 3/2/5, PT1, PT2, PT3 và PT4. Log thật nằm trong `anh/*.txt` và `anh/*.log`; ảnh cửa sổ thật là các PNG bên dưới. Docker Desktop được truy cập bằng quyền cho phép, broker Bài 6 vẫn để nguyên.
- Git: thay đổi chỉ nằm trong folder Bài 7; chưa stage, commit, push hoặc mở PR. Lịch sử branch hiện tại có 248 commit, nhưng chưa có commit Bài 7. Git metadata ở chế độ chỉ đọc nên chưa stage/commit/push được.




