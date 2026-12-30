# Bài thực hành 8 — OpsDemo và EduSubmit

**Sinh viên:** Đặng Quốc Trung · **MSSV:** `dtc245200016` · **Nhánh:** `bai8-dtc245200016`

Tài liệu đối chiếu: `Bai8_Huong-dan-lam-bai_SV.pdf` (46 trang). Thư mục `EventDrivenNotificationSystem` dưới đây là hệ thống EduSubmit mang sang từ Bài 7; tên thư mục khác ví dụ `EduSubmitCompose` trong phụ lục, nhưng các project và service giữ đúng chức năng.

## Cấu trúc và cách chạy

| Hệ thống | Vai trò | Cổng máy chủ |
|---|---|---|
| OpsDemo WebApi | Liveness, readiness, cấu hình, gọi Backend, retry và tạo job | 5000 |
| OpsDemo BackendWorker | Fault switch, lưu task, xử lý nền, chống trùng theo key | 5100 |
| EduSubmit RabbitMQ | Hàng đợi, exchange topic, trang quản trị | 5672, 15672 |
| Submission.Api | Nhận bài, đưa job vào RabbitMQ, theo dõi Processing/Failed | 5200 |
| Notification.Api | Nhận sự kiện và phát SignalR | 5300 |
| Grading.Worker | Chấm bài, phát `submission.graded` | nội bộ |
| Analytics.Worker | Nhận `submission.received` và `submission.graded` | nội bộ |
| Submission.RealtimeClient | Nộp bài và chờ điểm qua SignalR | chạy một lần |

Từ thư mục `Bai8`, chạy:

```powershell
dotnet build .\OpsDemo\OpsDemo.slnx
dotnet build .\EventDrivenNotificationSystem\EventDrivenNotificationSystem.slnx
docker compose -f .\OpsDemo\compose.yaml up -d --build
docker compose -f .\EventDrivenNotificationSystem\compose.yaml up -d --build
docker compose -f .\OpsDemo\compose.yaml ps
docker compose -f .\EventDrivenNotificationSystem\compose.yaml ps
powershell -ExecutionPolicy Bypass -File .\tests\smoke.ps1 -SkipCompose
```

Máy khách chạy một lần bằng `docker compose -f .\EventDrivenNotificationSystem\compose.yaml --profile client run --rm realtime-client`. Khi PT2 đã dừng worker, bắt buộc thêm `--no-deps` để Compose không tự bật worker trở lại. Dùng `OpsDemo/requests.http` cho 18 ca Ops (17 ca chính và ca 18 bổ sung theo trang 33), `EventDrivenNotificationSystem/requests.http` cho 9 ca Edu. Với Edu, sau ca 4 gán `@id` bằng `submissionId` thực nhận rồi mới gửi ca 5 và 6. Ca 9 chỉ dùng khi RabbitMQ đã dừng.

## Giải thích kỹ thuật

- Cấu hình WebApi lấy từ `appsettings.json`, môi trường và tham số dòng lệnh; `DEMO_RunMode` ghi đè chế độ chạy, tham số dòng lệnh có ưu tiên cuối. Chạy trực tiếp, Backend URL là `localhost:5100`. Trong Compose, WebApi gọi `http://backendworker:8080` qua DNS tên service; `localhost` trong container chỉ trỏ lại chính container.
- `/health` là liveness của WebApi và vẫn trả 200 khi Backend hỏng. `/health/ready` gọi `/health` của Backend một lần với giới hạn 2 giây; trả 503 khi không kết nối được. Healthcheck của Compose dùng liveness để không loại bỏ WebApi chỉ vì phụ thuộc tạm thời hỏng.
- `Microsoft.Extensions.Http.Resilience` 10.11.1 giới hạn mỗi lần gọi Backend 2 giây, toàn chuỗi tối đa 15 giây, tối đa 4 lần thử. Trả 5xx hoặc lỗi mạng/timeout sẽ thử lại theo exponential backoff khoảng 1/2/4 giây có jitter. Log ghi số lần, mili giây và nguyên nhân. Lỗi kéo dài trả 503; retry chỉ che được lỗi tạm thời. POST có thể bị gửi lại, nên cần `Idempotency-Key`.
- Backend tạo task rồi mới trả 500 khi bật `lose-reply`. Không có key, lần thử lại tạo task thứ hai cùng `jobId`. Có key, Backend tra kết quả cũ, không thêm task và trả `replay=true`. TaskStore khóa thao tác thêm để hai yêu cầu cùng key không cùng tạo task. Worker nền đánh dấu task `done` mỗi 5 giây, xử lý nốt khi nhận SIGTERM; SIGKILL không chạy `StopAsync`.
- EduSubmit dùng queue bền và message persistent để giữ job khi Grading.Worker dừng. Submission.Api tạo job và phát `submission.received`; worker phát `submission.graded`; Notification.Api nhận và chuyển thành thông báo SignalR. Analytics.Worker có queue riêng bind cả hai routing key. GET status ở Submission.Api vẫn `Processing` sau khi có điểm vì Bài 7 gửi kết quả qua Notification.Api, không cập nhật ngược store của Submission.Api.
- Nếu RabbitMQ tắt, `/health` của Submission.Api vẫn 200 vì chỉ kiểm tra tiến trình. POST mới trả 503 kèm `submissionId`, đánh dấu `Failed`; GET cùng ID trả `Failed`. Các kết nối RabbitMQ có thể phục hồi sau khi broker chạy lại. Grading.Worker thử kết nối lần đầu theo 1/2/4/8 giây có jitter; Compose dùng `restart: on-failure:3` cho các dịch vụ Edu.

## Đối chiếu từng bước

| Bước | Nội dung có trong bài | Trạng thái mã/chạy |
|---|---|---|
| O1 | Solution, WebApi, BackendWorker, StudentInfo | PASS |
| O2 | Chạy hai project trên máy; cổng và launch settings | PASS trên cổng thay thế 6000/6100 do cổng 5000/5100 đang được Docker giữ; ảnh B1 cần chụp lại |
| O3 | WebApi gọi Backend và hiển thị MSSV | PASS trực tiếp và qua Compose; ảnh B1 cần chụp lại |
| O4 | Cấu hình phân lớp, `DEMO_RunMode`, `/api/config` | PASS |
| O5 | Liveness và readiness phân biệt Backend mất kết nối | PASS |
| O6 | Fault fail/slow/lose-reply, TaskStore, worker nền | PASS |
| O7 | Dockerfile nhiều giai đoạn, runtime image | PASS |
| O8 | Compose DNS, healthcheck, `depends_on` | PASS |
| O9 | Timeout, retry, backoff, jitter, 503 kéo dài | PASS qua API; ảnh B3 cần chụp lại |
| O10 | POST job, task list, idempotency, 18 ca HTTP | PASS qua API |
| O11 | Stop, kill, logs, stats, images | PASS: SIGTERM log; kill exit 137; image 342 MB |
| E1–E3 | Code EduSubmit, health, Dockerfiles | PASS |
| E4–E5 | Compose Edu, hostname `rmq-dtc245200016`, service healthy | PASS |
| E6 | RealtimeClient và SignalR | PASS qua chạy thật; ảnh B5 cần chụp lại |
| E7 | 9 ca HTTP và kết quả Graded | PASS qua API; ảnh B6 cần chụp lại |
| BT3 | Retry RabbitMQ có jitter, restart, Failed/503 | PASS |
| BT4 | Analytics.Worker, hai routing key | PASS qua log; cần ảnh B7 rõ hơn |

BT1 và BT2 không được giao trong PDF Bài 8. Phần 5 chỉ gợi ý BT3 và BT4, cộng tối đa 0,5 điểm nếu giảng viên chấp nhận. PDF không công bố bảng phân bổ điểm 10 chi tiết; README chung của lớp tại thời điểm đối chiếu cũng không có thang riêng cho Bài 8.

## Dự đoán và kết quả phá thử

| Thử nghiệm | Dự đoán trước khi chạy | Kết quả quan sát ngày 30/12/2026 | Giải thích |
|---|---|---|---|
| PT1a | Mất phản hồi sau xử lý khiến WebApi gửi lại POST; thiếu key sinh hai task | Cùng `jobId=1601` có 2 task trong `/api/tasks` | Lỗi mất phản hồi, không phải lỗi chưa xử lý; retry POST không tự lũy đẳng |
| PT1b | Cùng key sẽ trả kết quả task đầu tiên | `jobId=1602` có 1 task; phản hồi `replay=true` | Key nhận diện một thao tác nghiệp vụ dù HTTP gọi lại |
| PT2 | Worker dừng, client timeout, queue giữ job; bật lại sẽ chấm | Client timeout với ID 1609; `edusubmit.grading.jobs` Ready=3, Consumers=0; bật lại worker chấm 1609, 1610, 1611 | Lỗi một phần; Submission và RabbitMQ vẫn hoạt động; queue bền giữ job. Lệnh client dùng `--no-deps` |
| PT3 | Broker tắt, health của API vẫn 200 nhưng POST mới thất bại; phục hồi chấm được bài mới | HTTP 503 và `Failed` cho ID 1612; sau bật broker, ID 1613 thành `Graded`, score=8 | Liveness không kiểm tra broker; phụ thuộc chung bị ngắt, kết nối phục hồi |
| PT4 | Worker dùng `localhost` sẽ kết nối tới chính container, không tới broker | Log `BrokerUnreachableException` và retry; đổi lại `rabbitmq`, worker chạy | DNS tên service là địa chỉ đúng trong mạng Compose |

Các ID, số lượng Ready và thời gian là dữ liệu của lần chạy này; lần chạy mới sẽ khác. PT4 đã khôi phục `RabbitMq__HostName: rabbitmq`. Cả hai stack được kiểm tra lại sau phép thử.

## Minh chứng ảnh

Các file dưới đây là ảnh màn hình từ các phiên trước. Định dạng PNG đã được sửa đúng chữ ký tệp và tất cả dưới 1 MB, nhưng **nhiều ảnh chưa đạt nội dung theo PDF**. Không dùng chúng để kết luận đủ minh chứng. Cần chụp lại trên desktop tương tác trước khi nộp.

| Ảnh | Yêu cầu cần nhìn thấy | Đánh giá hiện tại |
|---|---|---|
| [B1](anh/B1.png) | Hai terminal `dotnet run` và HTTP ca 4 | Cần chụp lại: thiếu một ứng dụng và phản hồi |
| [B2](anh/B2.png) | Compose Ops healthy, cấu hình/ca 3 | Cần chụp lại: chưa đủ cấu hình |
| [B3](anh/B3.png) | Ca 6 elapsedMs, log retry | Cần chụp lại: đường dẫn/HEAD bị cuộn mất |
| [B4](anh/B4.png) | Compose Edu services | Cần chụp lại: cửa sổ chồng lấn |
| [B5](anh/B5.png) | Client nhận điểm và RabbitMQ Connections | Cần chụp lại: thiếu client và tab Connections |
| [B6](anh/B6.png) | VS Code ca 5 bên trái, response Graded bên phải | Cần chụp lại: hiện chỉ có terminal |
| [PT1a](anh/PT1a.png) | Ca 13 và danh sách task ca 16 | Cần chụp lại: thiếu danh sách; mã đã sửa |
| [PT1b](anh/PT1b.png) | Ca 15 và danh sách task ca 16 | Cần chụp lại: dữ liệu cũ không còn đúng |
| [PT2a](anh/PT2a.png) | Client timeout và Queues Ready/Consumers | Cần chụp lại: thiếu tab Queues |
| [PT2b](anh/PT2b.png) | Worker bật lại, log chấm bài tồn | Cần chụp lại: ảnh cũ trùng PT2a |
| [PT3a](anh/PT3a.png) | Ca 9 HTTP 503, ca 1 HTTP 200, `compose ps` | Cần chụp lại: thiếu phản hồi 503/200 |
| [PT3b](anh/PT3b.png) | Nộp bài mới sau khi broker bật lại | Cần chụp lại: thiếu kết quả bài mới |
| [PT4](anh/PT4.png) | Dòng tạm `localhost`, `ps -a`, log lỗi | Cần chụp lại: ảnh cũ dùng `wrong-rabbit` |
| [B7](anh/B7.png) | Analytics nhận hai loại sự kiện | Có log nhưng nhiều cửa sổ; nên chụp lại |

Khi chụp lại, cần thấy thư mục chứa MSSV, MSSV trong dữ liệu/log, thao tác và kết quả, ngày giờ, `git rev-parse --short HEAD` cùng kết quả thật; mở từng file sau khi lưu. Không chỉnh mã commit hay dựng lại terminal từ log. Những ảnh hiện tại được giữ để không mất lịch sử minh chứng cho tới khi thay bằng ảnh desktop mới.

Trình tự chụp và khôi phục từng thí nghiệm: [CHUP_ANH.md](CHUP_ANH.md).

## Kiểm thử

Sau sửa mã, `dotnet build` hai solution trả 0 warning/0 error. `tests/smoke.ps1 -SkipCompose` đạt 20/20 kiểm tra: liveness/readiness, MSSV, DNS, retry, PT1 không khóa/có khóa, JSON lỗi, Edu health, 404/400, POST 202, Processing và Graded. Thử riêng O9: 10 lần fault trả 503 sau khoảng 7,3 giây; một lần slow 3 giây phục hồi HTTP 200 sau khoảng 2,9 giây. PT2–PT4 đã chạy và khôi phục như bảng trên. Sau khi chụp ảnh mới, cần chạy lại smoke và kiểm tra trạng thái Git lần cuối.
