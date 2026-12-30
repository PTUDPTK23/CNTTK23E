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
| O2 | Chạy hai project trên máy; cổng và launch settings | PASS trên cổng 5000/5100, ảnh B1 ghi hai lệnh `dotnet run` |
| O3 | WebApi gọi Backend và hiển thị MSSV | PASS trực tiếp và qua Compose; B1 có HTTP 200 và MSSV |
| O4 | Cấu hình phân lớp, `DEMO_RunMode`, `/api/config` | PASS |
| O5 | Liveness và readiness phân biệt Backend mất kết nối | PASS |
| O6 | Fault fail/slow/lose-reply, TaskStore, worker nền | PASS |
| O7 | Dockerfile nhiều giai đoạn, runtime image | PASS |
| O8 | Compose DNS, healthcheck, `depends_on` | PASS |
| O9 | Timeout, retry, backoff, jitter, 503 kéo dài | PASS qua API; B3 có hai lần retry và `elapsedMs=2237` |
| O10 | POST job, task list, idempotency, 18 ca HTTP | PASS qua API |
| O11 | Stop, kill, logs, stats, images | PASS: SIGTERM log; kill exit 137; image 342 MB |
| E1–E3 | Code EduSubmit, health, Dockerfiles | PASS |
| E4–E5 | Compose Edu, hostname `rmq-dtc245200016`, service healthy | PASS |
| E6 | RealtimeClient và SignalR | PASS; B5 có SignalR score=8 và RabbitMQ Connections |
| E7 | 9 ca HTTP và kết quả Graded | PASS; B6 có ca 5 HTTP 200, `Graded`, score=8 |
| BT3 | Retry RabbitMQ có jitter, restart, Failed/503 | PASS |
| BT4 | Analytics.Worker, hai routing key | PASS; B7 có hai binding và hai sự kiện của ID 1629 |

BT1 và BT2 không được giao trong PDF Bài 8. Phần 5 chỉ gợi ý BT3 và BT4, cộng tối đa 0,5 điểm nếu giảng viên chấp nhận. PDF không công bố bảng phân bổ điểm 10 chi tiết; README chung của lớp tại thời điểm đối chiếu cũng không có thang riêng cho Bài 8.

## Dự đoán và kết quả phá thử

| Thử nghiệm | Dự đoán trước khi chạy | Kết quả quan sát ngày 30/12/2026 | Giải thích |
|---|---|---|---|
| PT1a | Mất phản hồi sau xử lý khiến WebApi gửi lại POST; thiếu key sinh hai task | Cùng `jobId=1610` có 2 task trong `/api/tasks` | Lỗi mất phản hồi, không phải lỗi chưa xử lý; retry POST không tự lũy đẳng |
| PT1b | Cùng key sẽ trả kết quả task đầu tiên | `jobId=1611` có 1 task; phản hồi `replay=true` | Key nhận diện một thao tác nghiệp vụ dù HTTP gọi lại |
| PT2 | Worker dừng, client timeout, queue giữ job; bật lại sẽ chấm | Client timeout với ID 1624; `edusubmit.grading.jobs` Ready=6, Consumers=0 (gồm các job 1621–1626); bật lại worker chấm đủ 1621–1626 | Lỗi một phần; Submission và RabbitMQ vẫn hoạt động; queue bền giữ job. Lệnh client dùng `--no-deps` |
| PT3 | Broker tắt, health của API vẫn 200 nhưng POST mới thất bại; phục hồi chấm được bài mới | HTTP 503 và `Failed` cho ID 1628, `/health` vẫn 200; sau bật broker, ID 1629 nhận SignalR score=8 | Liveness không kiểm tra broker; phụ thuộc chung bị ngắt, kết nối phục hồi |
| PT4 | Worker dùng `localhost` sẽ kết nối tới chính container, không tới broker | Log `BrokerUnreachableException` và retry; đổi lại `rabbitmq`, worker chạy | DNS tên service là địa chỉ đúng trong mạng Compose |

Các ID, số lượng Ready và thời gian là dữ liệu của lần chạy này; lần chạy mới sẽ khác. PT4 đã khôi phục `RabbitMq__HostName: rabbitmq`. Cả hai stack được kiểm tra lại sau phép thử.

## Minh chứng ảnh

Đã chụp lại trực tiếp từ desktop Windows ngày 30/12/2026 bằng `System.Drawing.Graphics.CopyFromScreen` trong phiên đăng nhập. Tất cả 14 tệp PNG có kích thước 1920×1080, nhỏ hơn 1 MB. Đã mở từng tệp sau khi lưu và đối chiếu thao tác, kết quả, MSSV, đường dẫn thư mục và `git rev-parse --short HEAD` thực tế (`b3c8b022` tại thời điểm chụp). Các thông báo lỗi trong PT3/PT4 là kết quả phá thử có chủ đích; cấu hình đã khôi phục sau ảnh.

| Ảnh | Nội dung quan sát được | Đánh giá |
|---|---|---|
| [B1](anh/B1.png) | Hai `dotnet run`, WebApi gọi Backend, HTTP 200 ca 4 | Đạt |
| [B2](anh/B2.png) | Ops Compose hai service healthy; `/api/config` dùng DNS `backendworker` | Đạt |
| [B3](anh/B3.png) | Ca 6 HTTP 200, `elapsedMs=2237`, hai dòng retry | Đạt |
| [B4](anh/B4.png) | Edu Compose năm service, hostname RabbitMQ theo MSSV, health 200 | Đạt |
| [B5](anh/B5.png) | RabbitMQ Connections và client SignalR ID 1620, score 8 | Đạt |
| [B6](anh/B6.png) | VS Code ca 5 và response HTTP 200 `Graded`, ID 1620, score 8 | Đạt |
| [PT1a](anh/PT1a.png) | Không có key: job 1610 xuất hiện hai task | Đạt |
| [PT1b](anh/PT1b.png) | Có key: job 1611 một task, `replay=true` | Đạt |
| [PT2a](anh/PT2a.png) | Worker tắt, client timeout; queue Ready=6, Consumers=0 | Đạt |
| [PT2b](anh/PT2b.png) | Worker bật lại, Ready=0, Consumers=1; log chấm ID 1621–1626 | Đạt |
| [PT3a](anh/PT3a.png) | Broker tắt, POST HTTP 503/Failed ID 1628, health HTTP 200 | Đạt |
| [PT3b](anh/PT3b.png) | Broker phục hồi, bài mới ID 1629 nhận SignalR score 8 | Đạt |
| [PT4](anh/PT4.png) | Dòng `localhost` tạm trong Compose và log `BrokerUnreachableException` | Đạt |
| [B7](anh/B7.png) | Analytics có hai binding, nhận hai sự kiện của ID 1629 | Đạt |

<details><summary>Mở ảnh OpsDemo: B1–B3, PT1a–PT1b</summary>

![B1: hai tiến trình và HTTP 200](anh/B1.png)
![B2: Compose và cấu hình](anh/B2.png)
![B3: retry](anh/B3.png)
![PT1a: hai task không có key](anh/PT1a.png)
![PT1b: một task có key](anh/PT1b.png)

</details>

<details><summary>Mở ảnh EduSubmit: B4–B7, PT2a–PT4</summary>

![B4: Compose EduSubmit](anh/B4.png)
![B5: Connections và SignalR](anh/B5.png)
![B6: VS Code và kết quả chấm](anh/B6.png)
![PT2a: queue khi worker tắt](anh/PT2a.png)
![PT2b: worker xử lý job tồn](anh/PT2b.png)
![PT3a: broker tắt](anh/PT3a.png)
![PT3b: broker phục hồi](anh/PT3b.png)
![PT4: cấu hình sai tạm thời](anh/PT4.png)
![B7: Analytics nhận hai sự kiện](anh/B7.png)

</details>

Trình tự tái chụp và khôi phục từng thí nghiệm: [CHUP_ANH.md](CHUP_ANH.md).

## Kiểm thử

Ngày 30/12/2026, sau khi khôi phục cấu hình PT4, `dotnet build` cả OpsDemo và EduSubmit với NuGetAudit mặc định đều thành công, mỗi solution **0 warning, 0 error**. `tests/smoke.ps1 -SkipCompose` đạt **20/20**: liveness/readiness, MSSV, DNS, retry, PT1 không khóa/có khóa, JSON lỗi, Edu health, 404/400, POST 202, Processing và Graded. `docker compose config --quiet` của hai hệ thống hợp lệ; Ops có hai service healthy, Edu có RabbitMQ/Submission.Api/Notification.Api healthy, Grading.Worker và Analytics.Worker running. PT2–PT4 đã chạy bằng dịch vụ thật và khôi phục như bảng trên. Phép thử O9 riêng trước đó: 10 lần fault trả 503 sau khoảng 7,3 giây; một lần slow 3 giây phục hồi HTTP 200 sau khoảng 2,9 giây.

Ảnh ghi HEAD `b3c8b022` vì được chụp trước commit cập nhật ảnh và README. Không sửa hay dựng lại mã commit trong ảnh. Khi nộp, dùng HEAD mới nhất; ảnh vẫn chứng minh trạng thái mã đã được chạy và kiểm thử.
