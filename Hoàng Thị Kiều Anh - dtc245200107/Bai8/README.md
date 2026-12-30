# Bài 8 – Vận hành hệ thống phân tán

**Sinh viên:** Hoàng Thị Kiều Anh · **MSSV:** `dtc245200107` · **Lớp:** CNTTK23E

## Trạng thái

Hai solution .NET 10 đã build 0 warning, 0 error. OpsDemo và EduSubmit đã build image và chạy bằng Docker Compose; các endpoint, retry, Idempotency-Key, SignalR, queue và bốn phá thử đã được chạy thật trong Docker Desktop ngày 2026-12-30. Có 8 commit cục bộ trở lên, không push.

Chưa hoàn thành ảnh minh chứng: môi trường chạy lệnh không có desktop capture hoạt động. `Graphics.CopyFromScreen` trả lỗi Win32 “The handle is invalid”, và không có công cụ chụp UI khác được cấp. Vì vậy `anh/` hiện không có ảnh; không ảnh nào được tạo giả. Các ca kiểm thử bên dưới có log/output thực tế trong lịch sử phiên làm việc nhưng chưa có ảnh B1–B6/PT1–PT4.

## Thông tin build và chạy

```powershell
cd "Hoàng Thị Kiều Anh - dtc245200107/Bai8/OpsDemo"
dotnet build OpsDemo.slnx
docker compose up -d --build
docker compose ps
```

```powershell
cd "Hoàng Thị Kiều Anh - dtc245200107/Bai8/EduSubmitCompose"
dotnet build EventDrivenNotificationSystem.slnx
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose --profile client run --rm realtime-client
```

Compose EduSubmit dùng `rabbitmq` làm DNS service name, hostname broker `rmq-dtc245200107`, cổng 5672/15672; APIs dùng 5200/5300. OpsDemo dùng 5000/5100 và WebApi gọi `http://backendworker:8080` trên mạng Compose.

## Kiến trúc và kỹ thuật

### OpsDemo

- `src/Shared/StudentInfo.cs`: MSSV và `IdBase`. Bốn số cuối `0107` được parse thành 107; job đầu là `107 * 100 + 1 = 10701`.
- `BackendWorker`: `/health`, `/api/work`, `/api/tasks`, `/admin/fault`, `DELETE /admin/fault`; fault switch có `fail`, `slow`, `lose-reply`. `TaskStore` lưu task và map Idempotency-Key tới kết quả cũ. `DemoWorkerService` xử lý task mỗi 5 giây và ghi log cấu trúc; StopAsync xử lý task còn lại.
- `WebApi`: `/health` chỉ kiểm tra tiến trình; `/health/ready` gọi health của Backend; `/api/config`; `/api/status`; `/api/jobs`. Resilience handler `Microsoft.Extensions.Http.Resilience` 10.11.1 giới hạn 3 retry, exponential backoff, jitter, timeout từng lượt 2 giây và tổng 15 giây.
- Dockerfile build bằng SDK 10.0 và chạy ASP.NET 10.0. Image gọi `dotnet <service>.dll --health`, không phụ thuộc curl. Compose chờ Backend healthy và cấp DNS nội bộ theo tên service.

`requests.http` có 18 ca, bao gồm status/readiness/config, fail/slow, retry, lỗi kéo dài, hai trường hợp PT1, danh sách task, JSON sai và POST bình thường.

### EduSubmitCompose

`EventDrivenNotificationSystem.slnx` chứa năm project giữ nghiệp vụ Bài 7: Contracts (message/DTO), Submission.Api (nhận và publish job), Grading.Worker (chấm và publish event), Notification.Api (nhận event, lưu notification và SignalR hub), Submission.RealtimeClient (đăng ký SignalR trước khi nộp). Queue grading bền là `edusubmit.grading.jobs`; Notification.Api bind exchange/routing key theo source Bài 7.

Bốn Dockerfile nằm trong `docker/`: hai API dùng `aspnet:10.0`; worker và client dùng `runtime:10.0`; tất cả build bằng `sdk:10.0`. RabbitMQ healthcheck là `rabbitmq-diagnostics -q check_port_connectivity`; các dịch vụ ứng dụng chờ RabbitMQ healthy. Client chạy theo profile `client` và truyền URL nội bộ qua service name.

`requests.http` có 9 ca. `@id=10708` là submission thực tế nhận SignalR Graded, score 8/10. RabbitMQ Management client_properties.connection_name hiển thị `Notification.Api-dtc245200107` và `Grading.Worker-dtc245200107`.

## Kết quả đã quan sát

### Build và stack

- `dotnet build OpsDemo.slnx`: thành công, 0 warning, 0 error.
- `dotnet build EventDrivenNotificationSystem.slnx`: thành công, 0 warning, 0 error.
- `docker compose up -d --build` OpsDemo: hai container healthy.
- EduSubmit `docker compose --profile client build`: bốn image build thành công. `docker compose ps`: RabbitMQ, Submission.Api, Notification.Api healthy; Grading.Worker Up.
- Health CLI của Submission.Api và Notification.Api in `Healthy dtc245200107` kèm machine/container.

### HTTP và retry OpsDemo

- `/health` và `/health/ready`: HTTP 200 khi Backend khỏe. Khi Backend dừng, `/health` vẫn 200 còn `/health/ready` và `/api/status` trả 503; sau khi bật lại, `/api/status` trả 200. `/api/config` trả `runMode=docker-compose`, `backendUrl=http://backendworker:8080`.
- Thứ tự cấu hình chạy tay đã quan sát: `appsettings.json` → `DEMO_RunMode=bien-moi-truong` → đối số `--RunMode=dong-lenh`; giá trị sau cùng thắng.
- Fail 2 lần rồi GET `/api/status`: HTTP 200 sau 1,418 ms; log retry có reason HTTP 503.
- Slow 3 giây một lần rồi GET `/api/status`: HTTP 200 sau 2,916 ms sau timeout/retry.
- Fail 10 lần: HTTP 503 sau tối đa bốn lần; log ghi đủ retry và reason.
- Ca 18 POST bình thường: jobId `10705`, Backend tạo taskNo 4, response HTTP 201.
- JSON sai ca 17: HTTP 400.

### PT1 – Backend hoàn tất nhưng phản hồi lỗi

Dự đoán trước: POST không có khóa sẽ bị retry và có thể tạo trùng; cùng khóa giúp Backend nhận ra replay.

- Không có Idempotency-Key: WebApi tạo `jobId=10701`; Backend nhận hai lần do retry sau HTTP 500, tạo taskNo 1 và 2. Tổng task tăng 2.
- Có key `dtc245200107-bai8-pt1`: WebApi tạo `jobId=10702`; Backend tạo taskNo 3 rồi lần retry trả kết quả cũ (`replay=true`). Tổng task chỉ tăng 1.
- Log thực tế có `HTTP 500`, `TRUNG KHOA - tra lai ket qua cu`; worker đánh dấu task hoàn tất ở chu kỳ nền.

### PT2 – Dừng Grading.Worker

Dự đoán trước: API và RabbitMQ còn chạy; publish vẫn nhận 202, worker vắng mặt nên queue giữ job cho tới khi worker chạy lại.

- RealtimeClient đăng ký SignalR, nộp submission `10701`, rồi hết timeout theo dõi sau 30 giây.
- Hai POST tiếp theo nhận `202 Processing`, submission `10702` và `10703`.
- Snapshot RabbitMQ Management trong lúc dừng cho thấy `Ready=1`, `Consumers=0`; sau khi bật worker, log grading ghi các bài `10701`, `10702`, `10703`; queue sau xử lý về `Ready=0`, `Consumers=1`. Có snapshot chuyển tiếp khác `Ready=0`, `Consumers=1`, rồi ngay sau khi worker khởi động `unacked=2`; do đó số Ready phụ thuộc thời điểm lấy mẫu, còn log worker xác nhận xử lý bù.
- Khôi phục bằng `docker compose start grading-worker`.

### PT3 – Dừng RabbitMQ

Dự đoán trước: liveness của API vẫn 200, nhưng gửi bài thất bại vì dependency chung không nhận kết nối.

- Khi broker dừng, POST ca 9 trả HTTP 500 từ lỗi `BrokerUnreachableException`; `/health` vẫn HTTP 200 vì đây là liveness, không kiểm tra RabbitMQ.
- Submission `10704` được tạo trạng thái `Processing` trước khi publish lỗi và vẫn ở `Processing` sau khi broker lên; source Bài 7 không đánh dấu Failed/replay lại job này.
- Sau khi bật broker, worker tự kết nối lại do `restart: on-failure`; Notification.Api cần `docker compose up -d` để chạy lại sau khi BackgroundService kết thúc host. RealtimeClient nộp bài mới `10705`, nhận SignalR `Graded`, score `8/10`.

### PT4 – Hostname sai

Dự đoán trước: `localhost` trỏ vào chính worker container, không phải RabbitMQ service.

- Với `RabbitMq__HostName=localhost`, log worker ghi `Connection failed, host 127.0.0.1:5672` và `Connection refused`; container restart vì `on-failure`.
- Khôi phục `RabbitMq__HostName=rabbitmq`; worker lên và log `Grading.Worker dang nghe job...`.

### O11 – Stop và kill

- `docker compose stop backendworker`: log `Worker dang dung (SIGTERM)...` và `Tam biet!`.
- `docker compose kill backendworker`: `docker compose ps -a` ghi `Exited (137)`.
- BackendWorker được khởi động lại; hai container OpsDemo đều trở lại Up.

## Giải thích các kết quả phá thử

| Ca | Dự đoán trước khi chạy | Kết quả thực tế | Nguyên nhân và cách khôi phục |
|---|---|---|---|
| PT1 | Retry POST không có khóa có thể tạo nhiều task; có khóa chỉ tạo một task. | Job `10701` tạo taskNo 1 và 2. Job `10702` với key `dtc245200107-bai8-pt1` chỉ tạo taskNo 3, lần gọi lại có `replay=true`. | `lose-reply` mô phỏng lỗi bỏ sót phản hồi: Backend đã lưu task rồi trả HTTP 500. WebApi coi 500 là lỗi tạm thời và gửi lại cùng job. `TaskStore` tra Idempotency-Key để trả kết quả cũ. Dữ liệu chống trùng hiện nằm trong RAM, nên chỉ bảo đảm trong vòng đời của Backend container. Xóa fault bằng `DELETE /admin/fault`. |
| PT2 | Dừng worker làm client chờ hết hạn, còn bài nộp vẫn được RabbitMQ giữ. | Client nộp `10701` rồi timeout 30 giây; hai POST khác nhận 202 với ID `10702`, `10703`. Có snapshot queue `Ready=1`, `Consumers=0`. Sau khi worker chạy lại, log ghi đã chấm cả ba ID, queue ổn định ở `Ready=0`, `Consumers=1`. | API trả 202 sau khi publish job, không đợi chấm. Queue được khai báo durable và message persistent; worker ACK sau khi xử lý. Snapshot quản trị lấy trong lúc trạng thái đổi nên Ready có thể khác số POST vừa gửi; cần đối chiếu thêm log và số unacked. Khôi phục bằng `docker compose start grading-worker`. |
| PT3 | Dừng RabbitMQ làm publish lỗi nhưng liveness của API vẫn có thể trả 200. | POST ca 9 trả 500; `/health` trả 200. Submission `10704` vẫn `Processing` sau khi broker trở lại. Bài mới `10705` được chấm `8/10`. | RabbitMQ là phụ thuộc chung của publisher, worker và subscriber. Submission.Api ghi `Processing` vào bộ nhớ trước khi publish, nên publish thất bại để lại bản ghi chưa có job trong queue. Health hiện chỉ kiểm tra tiến trình. Khôi phục bằng `docker compose start rabbitmq`, chờ healthy rồi `docker compose up -d` cho các dịch vụ cần chạy lại. |
| PT4 | Worker trỏ `localhost` sẽ kết nối vào chính container thay vì broker. | Log ghi `127.0.0.1:5672 Connection refused`, worker ở trạng thái Restarting. | Mỗi container có vòng mạng riêng; tên service `rabbitmq` mới được Compose DNS giải ra IP broker trên mạng chung. Đặt lại `RabbitMq__HostName=rabbitmq`, chạy `docker compose up -d` và kiểm tra worker Up. |

`docker compose stop` gửi SIGTERM để .NET gọi `StopAsync`, xử lý task còn lại và ghi log; `docker compose kill` gửi SIGKILL nên không có bước dừng êm và quan sát được exit code 137. `--health` tự gọi HTTP `/health` của chính container; readiness của WebApi dùng client riêng không retry để phản ánh trạng thái Backend tại thời điểm hỏi. Backoff theo cấp số nhân và jitter làm các lần gọi lại giãn ra, nhưng không sửa được lỗi kéo dài; lần fail 10 lượt vẫn trả HTTP 503.

## Đối chiếu mục chấm điểm

| Mục | Bằng chứng hiện có | Việc còn thiếu |
|---|---|---|
| Chạy được (4) | Build hai solution 0 lỗi; hai stack Compose đã chạy healthy; HTTP, SignalR và RabbitMQ được kiểm tra thực tế. | Ảnh B1–B6 chưa chụp được. |
| Phá thử (2) | PT1–PT4 có ID, HTTP status, queue và log thực tế ở trên. | Ảnh PT1a–PT4 chưa chụp được. |
| Giải thích (2) | Dự đoán, kết quả, nguyên nhân và khôi phục của từng ca trong bảng này. | Cần đối chiếu ảnh thật sau khi chụp. |
| requests.http (1) | OpsDemo có 18 ca; EduSubmitCompose có 9 ca. | Cập nhật `@id` từ POST mới nếu chạy lại sau khi container khởi động lại. |
| Git & PR (1) | 11 commit cục bộ trên nhánh `bai8-dtc245200107`, Git status sạch. | Chưa có remote lớp, chưa push và chưa tạo PR theo yêu cầu chờ xác nhận. |
| Cộng (0,5) | Chưa làm BT3/BT4. | Bài cộng điểm chỉ thực hiện sau khi đủ minh chứng bắt buộc. |

## Ảnh minh chứng

Các tên bắt buộc còn thiếu do lỗi capture màn hình thật nêu ở đầu README:

`B1.png`, `B2.png`, `B3.png`, `B4.png`, `B5.png`, `B6.png`, `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`.

Cần chụp trực tiếp trên desktop có thể truy cập, với terminal/VS Code/Management UI hiển thị kết quả và MSSV; lưu vào `anh/` bằng đúng tên. B7 không làm vì chưa hoàn tất và chụp được bằng chứng của toàn bộ yêu cầu bắt buộc.



