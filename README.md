# Bài 7 — Event-driven và pub/sub với RabbitMQ

- Sinh viên: **Đàm Văn Việt**, MSSV **dtc245200682**.
- Email Git: `dtc245200682@ictu.edu.vn`; tài khoản GitHub: `Viet0810`.

## Cấu trúc thư mục

```text
Đàm Văn Việt - dtc245200682/
└── Bai7/
    ├── PubSubDemo/                         # Phần 2: publisher và subscriber
    │   ├── PubSubDemo.slnx
    │   └── src/
    │       ├── EventContracts/
    │       ├── EventPublisher/
    │       └── EventSubscriber/
    ├── EventDrivenNotificationSystem/      # Phần 3: nộp bài và thông báo
    │   ├── EventDrivenNotificationSystem.slnx
    │   ├── requests.http
    │   └── src/
    │       ├── EduSubmit.Contracts/
    │       ├── Submission.Api/
    │       ├── Grading.Worker/
    │       ├── Notification.Api/
    │       ├── Submission.RealtimeClient/
    │       └── Analytics.Worker/
    ├── anh/                               # B1–B7, PT1, PT2a/b, PT3, PT4a/b
    ├── evidence/                          # Kết quả và log kiểm thử
    ├── chay.ps1                           # Chọn chương trình để chạy
    ├── verify.py                          # Kiểm thử tích hợp
    ├── LENH-CHUP-ANH.md
    ├── NOI-DUNG-PR.md
    └── README.md
```

## Điều kiện và cách chạy

Windows PowerShell, .NET SDK 10, Docker Desktop, RabbitMQ 3 management,
VS Code với REST Client (`humao.rest-client`). Cổng 5672, 15672, 5200, 5300 phải sẵn sàng.

```powershell
cd D:\ptudpt\bai7
dotnet build .\PubSubDemo
dotnet build .\EventDrivenNotificationSystem
```

Dừng chương trình cùng solution trước khi build để tránh Windows khóa file.
Nếu chưa có RabbitMQ:

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200682 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Giữ terminal Docker chạy. Trang quản trị: http://localhost:15672, `guest / guest`.
Không chạy lại lệnh tạo container nếu nó đang chạy. Container dùng `--rm` nên khi
dừng sẽ bị xóa cùng dữ liệu không gắn volume; không dùng việc này để thử hàng đợi bền.

Mỗi lệnh sau ở terminal riêng, trong thư mục Bai7:

| Hệ thống | Thứ tự chạy |
|---|---|
| PubSubDemo | `.\chay.ps1 order`, `user`, `all`, sau cùng `publish` |
| EduSubmit | `.\chay.ps1 api`, `noti`, `worker`, sau cùng `client` |
| Cộng điểm | `.\chay.ps1 analytics` trước khi gửi bài mới |

Các tên ở cột phải là đối số của `chay.ps1`; ví dụ `.\chay.ps1 user`.
Script chỉ chọn project và truyền cấu hình; không tạo kết quả giả.
Nếu execution policy chặn script, chạy:

```powershell
powershell -ExecutionPolicy Bypass -File .\chay.ps1 api
```

Lệnh chạy trực tiếp tương đương (đứng ở EventDrivenNotificationSystem):

```powershell
dotnet run --no-build --project src/Submission.Api --launch-profile http
dotnet run --no-build --project src/Notification.Api --launch-profile http
dotnet run --no-build --project src/Grading.Worker
dotnet run --no-build --project src/Submission.RealtimeClient
dotnet run --no-build --project src/Analytics.Worker
```

Hướng dẫn từng ảnh và phá thử: [LENH-CHUP-ANH.md](LENH-CHUP-ANH.md).

## Luồng và giao thức

### PubSubDemo

```mermaid
flowchart LR
    P[EventPublisher] -->|AMQP: 5 sự kiện JSON| E{demo.events<br/>Topic exchange}
    E -->|order.*| Q1[demo.subscriber.order.star]
    E -->|user.*| Q2[demo.subscriber.user.star]
    E -->|#| Q3[demo.subscriber.hash]
    Q1 --> S1[Subscriber order.*<br/>Nhận 3 sự kiện]
    Q2 --> S2[Subscriber user.*<br/>Nhận 2 sự kiện]
    Q3 --> S3[Subscriber #<br/>Nhận 5 sự kiện]
```

PubSubDemo: EventPublisher phát JSON vào topic exchange `demo.events` qua AMQP.
Ba subscriber tạo hàng đợi riêng, bind theo `order.*`, `user.*`, `#`.
Publisher mặc định phát order.created, order.paid, order.shipped,
user.registered, user.updated. Ba bên nhận lần lượt 3, 2, 5 bản sao.
Hàng đợi subscriber exclusive, auto-delete, không durable.

### EventDrivenNotificationSystem

```mermaid
sequenceDiagram
    participant C as Submission.RealtimeClient
    participant A as Submission.Api :5200
    participant Q as RabbitMQ: grading.jobs
    participant W as Grading.Worker
    participant E as RabbitMQ: submission.events
    participant N as Notification.Api :5300
    participant T as Analytics.Worker

    Note over N,E: Notification.Api tạo hàng đợi riêng và bind submission.graded khi khởi động
    Note over T,E: Analytics có hàng đợi riêng bind submission.*
    C->>N: Kết nối SignalR /hubs/submissions
    C->>A: POST /api/submissions
    A->>Q: Publish GradingJobMessage
    A->>E: Publish submission.received
    E-->>T: Chuyển bản sao qua hàng đợi Analytics
    A-->>C: 202 Accepted, submissionId, Processing
    C->>N: WatchSubmission(id), vào nhóm submission:id
    Q->>W: Giao job chấm bài
    Note over W: Chấm theo độ dài câu trả lời, chờ khoảng 2 giây
    W->>E: Publish submission.graded
    W->>Q: Ack job
    E-->>N: Chuyển bản sao qua hàng đợi Notification
    E-->>T: Chuyển bản sao qua hàng đợi Analytics
    N->>N: Ghi JSONL và lưu thông báo
    N-->>C: SignalR SubmissionGraded, score
    N->>E: Ack delivery qua channel RabbitMQ
    Note over A: Kho trạng thái vẫn là Processing
```

Sơ đồ thể hiện một lần chạy thành công; job và sự kiện được xử lý bất đồng bộ,
nên thứ tự log giữa các tiến trình có thể khác nhau. Ack xác nhận delivery trên
channel RabbitMQ, không phải một sự kiện nghiệp vụ mới.

EduSubmit: client mở SignalR ở Notification.Api (5300), POST bài tới Submission.Api
(5200), nhận 202 Processing và mã bài. API gửi job vào `edusubmit.grading.jobs`.
Grading.Worker chấm sau khoảng 2 giây, phát `submission.graded` vào topic exchange
`edusubmit.submission.events`, rồi ack job. Notification.Api bind hàng đợi riêng
`edusubmit.notifications.submission-graded`, ghi JSONL, lưu kết quả, đẩy
`SubmissionGraded` tới nhóm SignalR `submission:<id>` rồi ack sự kiện.
Worker không gọi HTTP tới Notification.Api.

Mã bài bắt đầu 68201 sau mỗi lần API khởi động. Điểm theo độ dài câu trả lời đã trim:
ít nhất 80 ký tự: 10; ít nhất 40: 8; ít nhất 12: 6; còn lại: 3.

BT1: API phát thêm `submission.received`; Analytics.Worker có hàng đợi bền riêng
`edusubmit.analytics.submission-events`, bind `submission.*`, đếm mã bài đã nhận/chấm.
BT3: Notification.Api ghi từng dòng JSON vào `notifications.jsonl` cạnh file thực thi.
Lỗi ghi file dẫn tới nack không requeue, có log lỗi.

## Kiểm thử thực tế

Ngày 23/12/2026, SDK 10.0.403, RabbitMQ đang chạy trên máy sinh viên.
Build EduSubmit: 0 warning, 0 error. Publisher và subscriber đã build;
subscriber kiểm thử dùng output riêng để không đụng các tiến trình sinh viên đang mở.

Script `verify.py` dùng Python chuẩn, khởi động các tiến trình kiểm thử, dừng các
tiến trình do nó tạo trong finally, không dừng Docker hay terminal của sinh viên.
Nó cần cổng 5200/5300 trống và RabbitMQ management hoạt động.
Các hàng đợi pub/sub kiểm thử có suffix `.verify`, tách khỏi hàng đợi đang mở.

```powershell
dotnet build .\EventDrivenNotificationSystem
dotnet build .\PubSubDemo\src\EventPublisher
dotnet build .\PubSubDemo\src\EventSubscriber -o .\evidence\runtime\pubsub
python .\verify.py
```

Kết quả đã lưu tại [evidence/test-results.json](evidence/test-results.json).
Log tiến trình của lần chạy được giữ ở `evidence/*.log`.

| Ca | Mong đợi | Kết quả đã quan sát |
|---|---|---|
| PubSub mặc định | 3 / 2 / 5 | Đạt |
| dup | Nhận một lần, bỏ qua trùng, vẫn ack | Đạt |
| v2 | Đọc được sự kiện thêm Priority | Đạt |
| HTTP 1, 2 | 200 | Đạt |
| HTTP 3 | 202, mã đầu 68201 | Đạt |
| HTTP 4 | 200 Processing | Đạt |
| HTTP 5 | 200 Graded, score 8 | Đạt |
| HTTP 6, 7 | 404 | Đạt |
| HTTP 8 | JSON lỗi → 400 | Đạt |
| HTTP 9 | SignalR negotiate 200 | Đạt |
| Trường dữ liệu rỗng | 400 | Đạt |
| Client SignalR | Nhận kết quả sau chấm | Đạt, bài 68202 nhận score 8 |
| PT1 | order.* không nhận key ba cấp; order.# nhận | Đạt |
| PT2 | Tắt noti, Ready 2 / Consumers 0; bật lại nhận đủ | Đạt, bài 68203/68204 |
| PT3 | Worker chấm, client timeout 15 giây khi sai key | Đạt, bài 68205 |
| PT4 | Bật chống trùng xử lý 1, tắt xử lý 2 | Đạt |
| BT1 | Analytics nhận hai loại sự kiện | Đạt |
| BT3 | JSONL có bản ghi sau khi chấm | Đạt |

Không suy rộng rằng các lỗi mất kết nối, sập giữa publish/ack hay lỗi ổ đĩa đều đã
được tiêm lỗi kiểm thử. Các trường hợp đó chưa có bằng chứng trong lần chạy này.
Các ca trung gian trong PDF (chạy phiên bản code tạm từng bước) không được tái tạo
toàn bộ; bảng trên là kiểm thử bản cuối và PT1–PT4.

## Phá thử: kết quả và giải thích

Các lần chạy có ảnh dưới đây chưa ghi lại dự đoán trước khi thực hiện.
Không bổ sung dự đoán hồi tố. Phần giải thích dưới đây đối chiếu kết quả đã quan sát
với cơ chế RabbitMQ; sinh viên cần đọc và kiểm tra lại cách hiểu.

| Ca | Dự đoán trước lần chạy | Kết quả thực tế / ảnh | Giải thích |
|---|---|---|---|
| PT1 | Không ghi trước | ![PT1](anh/PT1.png) order.# nhận EVT-0682-83324c; order.* không nhận | order.created.v2 có ba từ. order.* chỉ khớp hai từ; order.# khớp cả phần created.v2. |
| PT2 | Không ghi trước | ![PT2a](anh/PT2a.png) Ready 2, noti dừng; ![PT2b](anh/PT2b.png) nhận lại 68212/68213, Ready 0 | Hàng đợi và binding đã tạo với durable=true, exclusive=false, autoDelete=false nên còn khi noti tắt. Worker phát vào exchange; hai sự kiện chờ trong hàng đợi riêng, được nhận khi dịch vụ bật lại. Khác trường hợp chưa có hàng đợi bind: exchange không giữ tin. |
| PT3 | Không ghi trước | ![PT3](anh/PT3.png) submission.grade, bài 68214 chấm nhưng client timeout | submission.grade không khớp binding submission.graded. Worker publish với mandatory=false nên không báo lỗi không có đích; noti không nhận để đẩy SignalR, client hết 15 giây. Log worker là chuỗi cố định, không xác nhận routing key thực tế. |
| PT4 | Không ghi trước | ![PT4a](anh/PT4a.png) 712ad7 bỏ qua trùng; ![PT4b](anh/PT4b.png) 66a01f nhận hai lần | Bật kiểm tra EventId thì bản thứ hai vẫn được ack nhưng không xử lý lại. Tắt kiểm tra thì hai delivery đều được xử lý. Với thanh toán, thiếu idempotency có thể ghi nhận hoặc thực hiện tác vụ hai lần. |

PT3 trong script dùng biến môi trường `Grading__RoutingKey=submission.grade`,
thay cho sửa tạm literal trong mã như hướng dẫn. PT4 dùng `--no-dedup` để bỏ qua
khối kiểm tra trùng, thay cho comment khối. Cả hai mặc định khôi phục hành vi đúng
khi chạy lại bằng tác vụ thường. Nếu tiêu chí bắt buộc thao tác sửa/comment source,
thực hiện đúng thao tác đó theo trang 37–38; không trình bày script như đã sửa source.

## Câu hỏi lý thuyết và giới hạn

1. **Job khác event?** Job yêu cầu làm việc; event thông báo một sự thật đã xảy ra.
   Một job giao cho một worker; mỗi hàng đợi đăng ký sự kiện nhận một bản sao.
2. **`*` khác `#`?** `*` khớp một từ; `#` khớp không hoặc nhiều từ, ngăn bằng dấu chấm.
3. **Exchange giữ tin không?** Không. Không có hàng đợi bind phù hợp thì tin phát với
   mandatory=false bị loại; durable exchange không thay thế hàng đợi.
4. **Vì sao vẫn ack tin trùng?** Đã xử lý nên phải kết thúc delivery để tránh giao lại.
   Kho EventId trong RAM chỉ chống trùng trong một lần chạy, không bảo đảm sau restart.
5. **Thêm Priority có hỏng subscriber cũ?** Không, bộ đọc bỏ trường JSON không biết.
   Đổi/xóa trường bắt buộc cần chiến lược version và validation khác.
6. **Tại sao API vẫn Processing?** API chưa đăng ký kết quả chấm. Có thể thêm subscriber
   riêng của API để cập nhật kho, thay vì để worker gọi ngược API.
7. **Vì sao lỗi ghi file không requeue=true?** Lỗi ổ đĩa/quyền có thể lặp vô hạn,
   làm vòng lặp tin độc. Bản thực hành nack không requeue; không cấu hình DLQ nên
   sự kiện bị loại. Hệ thống thật cần DLQ và quy trình xử lý lại, tránh mất dữ liệu.
8. **Bền tới đâu?** Hàng đợi bền và tin persistent không đồng nghĩa exactly-once.
   Bản này chưa có publisher confirms/outbox, chưa có retry/DLQ hoàn chỉnh.
   Publish job rồi publish received có thể chỉ thành công một phần khi broker lỗi;
   không bảo đảm giao dịch nguyên tử. Worker publish rồi ack cũng có cửa sổ giao trùng.
9. **SignalR có thể bỏ lỡ?** Có, client đăng ký nhóm sau POST có cửa sổ đua. Delay chấm
   2 giây giúp ca mẫu hoạt động nhưng không phải bảo đảm; cần đọc lại kết quả sau khi
   vào nhóm và đăng ký lại nhóm sau reconnect trong thiết kế hoàn chỉnh.

Kho bài, thông báo và bộ đếm nằm trong RAM. Không dùng mã bài reset khi khởi động
cho hệ thống nhiều instance hay production. guest/guest chỉ dùng thực hành localhost.

## Nhật ký và minh chứng

- Sinh viên đã tạo/built PubSubDemo, chạy Docker, publisher và ba subscriber;
  chụp ảnh thực tế B1, B2, B3.
- Hoàn thiện bản cuối publisher, các dịch vụ EduSubmit, client, Analytics, JSONL;
  thêm validation và xử lý JSON lỗi.
- Chạy tích hợp và lưu kết quả, tạo requests.http và script chụp ảnh.
- Đã kiểm tra và đặt tên ảnh B1–B7, PT1, PT2a/b, PT3, PT4a/b từ ảnh sinh viên lưu.
  Đã bổ sung giải thích dựa trên kết quả; các lần chạy có ảnh không ghi dự đoán trước.
- B2 bản cuối có order.shipped đúng PDF; ảnh cũ được giữ tại anh/B2-cu.png làm nhật ký.

![B1 RabbitMQ theo MSSV](anh/B1.png)
![B2 bản cuối nhận 3 / 2 / 5 sự kiện](anh/B2.png)
![B3 Bindings](anh/B3.png)
![B4 REST và SignalR](anh/B4.png)
![B5 Kết nối mang MSSV](anh/B5.png)
![B6 HTTP 200 Graded](anh/B6.png)
![B7 Analytics](anh/B7.png)

## Đối chiếu tiêu chí và phần nộp

| Hạng mục | Trạng thái |
|---|---|
| Máy chủ / worker | Có mã và kiểm thử luồng chính |
| Máy khách | Có REST + SignalR, xử lý lỗi kết nối và timeout |
| requests.http | 8 ca bắt buộc + negotiate + dữ liệu rỗng |
| README | Có thông tin, lệnh, giao thức, lý thuyết, kết quả và giải thích; chưa có template gốc, không ghi dự đoán trước các lần chạy |
| Ảnh | Đã lưu và đặt tên B1–B7, PT1, PT2a/b, PT3, PT4a/b |
| Git | Repository cục bộ, commit thực tế trong lần triển khai; xem git log |
| GitHub/PR | Chưa có remote, chưa push và chưa tạo PR |

Chưa tuyên bố hoàn tất bài nộp khi chưa đủ ảnh, nhận xét và GitHub/PR.
Khi nộp vào repo lớp, đặt `Đàm Văn Việt - dtc245200682/Bai7/` trên nhánh riêng
`bai7-dtc245200682` của fork Viet0810, đối chiếu README repo lớp trước khi mở PR.
