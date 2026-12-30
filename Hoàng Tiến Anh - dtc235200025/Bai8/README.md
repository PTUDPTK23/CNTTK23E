# Bài 8 — Vận hành hệ thống phân tán

**Hoàng Tiến Anh — dtc235200025 — CNTT K23E**

**Đã chụp đủ 14 ảnh B1–B7, PT1a–PT4**, có MSSV và đồng hồ Windows. Xem [danh sách ảnh](anh/README.md). Cấu hình lỗi PT4 đã khôi phục và container đã dừng sau khi chụp.

Nguồn yêu cầu: `Bai8_Huong-dan-lam-bai_SV.pdf`. EduSubmit dùng lại mã nguồn Bài 7 trong thư mục kế bên, thêm health check, Dockerfile và Docker Compose. MSSV trong hai `.env` trùng với `StudentInfo.cs`; mã khởi đầu là 2501.

## Chạy và chụp ảnh

Xem [HUONG_DAN_CHUP_ANH.md](HUONG_DAN_CHUP_ANH.md) để làm theo từng bước, lưu đủ B1–B6 và PT1a–PT4 vào `anh/`; B7 là phần cộng điểm BT4.

```powershell
cd OpsDemo
dotnet build
docker compose up -d --build --wait
# Các ca trong requests.http; hoàn thành PT1 rồi:
docker compose down
cd ../EduSubmitCompose
dotnet build
docker compose --profile client build
docker compose up -d --wait
docker compose run --rm realtime-client
```

RabbitMQ Management: http://localhost:15672, `guest / guest`. OpsDemo: WebApi 5000, BackendWorker 5100. EduSubmit: Submission.Api 5200, Notification.Api 5300, RabbitMQ 5672/15672. Các cổng phía trong container API là 8080.

## Giải thích các kỹ thuật

| Kỹ thuật | Thực hiện và ý nghĩa |
|---|---|
| Nhiều tiến trình | WebApi và BackendWorker tách riêng; Backend lỗi thì WebApi vẫn sống, trả lỗi phụ thuộc. |
| Cấu hình phân lớp | JSON → biến môi trường → DEMO_ → nạp lại dòng lệnh; nguồn nạp sau ghi đè. Thử `DEMO_RunMode` và `--RunMode=dong-lenh` ở O4. |
| Liveness/readiness | `/health` chỉ hỏi tiến trình còn phản hồi. OpsDemo `/health/ready` gọi Backend bằng client riêng, timeout 2 giây, không retry. |
| Docker nhiều giai đoạn | SDK restore/publish ở giai đoạn build; image cuối chỉ có runtime và kết quả publish. COPY csproj trước để tận dụng cache restore. |
| Mạng Compose | Gọi `backendworker:8080`, `rabbitmq`, `notification-api:8080`; localhost trong container là chính container đó. |
| Thứ tự khởi động | `depends_on: condition: service_healthy` chờ health check; không đảm bảo phụ thuộc luôn khỏe trong suốt vòng đời. |
| Log có cấu trúc | Các placeholder `{Tag}`, `{JobId}`, `{ElapsedMs}` là trường log giúp đối chiếu MSSV, yêu cầu, thời gian, lần retry. |
| Timeout/retry | 2 giây mỗi lần, 15 giây toàn chuỗi, tối đa 3 retry (4 lần thử), chờ exponential kèm jitter. Circuit breaker tiêu chuẩn cũng được giữ theo handler của đề. |
| Idempotency-Key | WebApi chuyển khóa sang Backend; Backend lưu kết quả theo khóa trong RAM, trả replay thay vì thêm task. Retry POST không khóa có thể thực hiện hai lần. |
| Dừng êm | SIGTERM gọi StopAsync để xử lý nốt và ghi log, .NET chờ tối đa 8 giây, Docker chờ 10 giây. SIGKILL không cho chạy cleanup, thường thoát 137. |
| Worker/queue | Durable queue và persistent message giữ job chờ worker; worker publish kết quả có confirmation trước khi ACK job. Giao lại vẫn có thể xảy ra. |
| SignalR | Notification.Api nhận sự kiện, lưu kết quả và push theo group submission:id; client trong container nhận URL từ đối số Compose. |

Để kiểm tra cấu hình O4, tắt WebApi trong Docker trước, chạy trong thư mục OpsDemo ba lần dưới đây; mỗi lần gửi ca 3 rồi Ctrl+C trước lần kế tiếp:

```powershell
dotnet run --project src/WebApi
$env:DEMO_RunMode = "bien-moi-truong"
dotnet run --project src/WebApi
dotnet run --project src/WebApi -- --RunMode=dong-lenh
Remove-Item Env:DEMO_RunMode
```

Ba kết quả runMode tương ứng: `appsettings.json`, `bien-moi-truong`, `dong-lenh`.

## Dự đoán trước khi phá thử

Đây là dự đoán để đối chiếu; hãy đọc và chỉnh theo hiểu biết của bạn trước khi tự thực hiện. Kết quả chạy kiểm tra kỹ thuật được ghi riêng trong `KET_QUA_KIEM_THU.md` khi có.

| Ca | Dự đoán và lý do | Kết quả tự quan sát, mã job/bài và ảnh |
|---|---|---|
| PT1a | Backend tạo task nhưng trả 500 mô phỏng send-omission; WebApi retry POST, không khóa nên có hai task cho một job. | Lần chụp Docker: job 2501 có task 1 và 2; HTTP 201 sau 831 ms. Dự đoán đúng: retry lặp lại tác dụng phụ vì không có khóa. Ảnh: [PT1a](anh/PT1a.png). |
| PT1b | Cùng lỗi mất phản hồi, retry mang cùng khóa nên trả kết quả cũ, chỉ một task và replay=true. | Lần chụp Docker: job 2502 chỉ có task 3, HTTP 200 sau 533 ms, replay=true. Dự đoán đúng: Backend nhận ra khóa và trả kết quả đã lưu, không tạo task thứ hai. Ảnh: [PT1b](anh/PT1b.png). |
| PT2 | Worker tắt nhưng API/broker còn sống: bài được nhận, client hết 15 giây chờ; Ready tăng, Consumers=0. Bật worker thì chấm các job đang chờ. | Lần chụp Docker: client chờ bài 2506 rồi timeout; thêm bài 2507, 2508, queue Ready=3/Consumers=0. Bật worker thì lần lượt chấm lúc 03:31:27, 03:31:29, 03:31:31 UTC, score=8. Hàng đợi giữ việc, các thành phần khác vẫn chạy. Ảnh: [PT2a](anh/PT2a.png), [PT2b](anh/PT2b.png). |
| PT3 | Broker là phụ thuộc chung; publish thất bại trong khi liveness API có thể vẫn Healthy. Kết nối consumer mặc định tự phục hồi khi broker trở lại; cần kiểm tra thực tế. | Lần chụp Docker: POST khi broker tắt trả 500, health vẫn 200. Sau khi bật broker, kết nối tự phục hồi; submission 2510 nhận score=8 qua SignalR lúc 03:32:47 UTC. Không cần restart các dịch vụ .NET. Publish lỗi không được lưu vào SubmissionStore vì store.Save nằm sau publish. Ảnh: [PT3a](anh/PT3a.png), [PT3b](anh/PT3b.png). |
| PT4 | localhost chỉ container worker, không phải RabbitMQ, nên kết nối ban đầu thất bại và worker thoát. Tên service rabbitmq được Docker DNS phân giải đúng. | Docker thực tế: worker Exited (139), log BrokerUnreachableException/Connection refused. Đã khôi phục RabbitMq__HostName=rabbitmq và worker chạy lại. Bài 7 chạy trên máy thật nên localhost trỏ tới broker được ánh xạ cổng; trong container thì localhost trỏ về worker. Ảnh: [PT4](anh/PT4.png). |

PT1 minh họa bỏ sót phản hồi: lỗi sau khi đã làm việc khác lỗi `fail` trước khi xử lý; `slow` minh họa timing failure. PT2 là lỗi một phần; hệ thống còn nhận việc dù tạm chưa chấm được. PT3 cho thấy liveness không kiểm tra phụ thuộc chung. Trong bản Bài 7 này, Submission.Api lưu trạng thái sau publish thành công; publish lỗi không tạo bản ghi Processing. Không áp đặt kết quả mẫu của phiên bản code khác.

## Giới hạn và dữ liệu

Task, khóa idempotency, trạng thái submission và notification nằm trong bộ nhớ, mất khi tiến trình khởi động lại. Khóa ở Backend bảo vệ việc tạo task, không tạo idempotency bền vững cho toàn bộ API WebApi. Submission.Api vẫn Processing sau khi chấm vì luồng kết quả đi tới Notification.Api theo thiết kế Bài 7. JSONL của Notification.Api nằm trong filesystem container; chưa cấu hình volume cho file này. Queue bền/message persistent không thay cho chiến lược lưu trữ toàn hệ thống; `compose down` không được dùng như thao tác bảo toàn dữ liệu để nộp sau.

## Cộng điểm BT4

Có `Analytics.Worker` từ Bài 7, Dockerfile riêng và `compose.analytics.yaml`. Không thay đổi Grading.Worker:

```powershell
docker compose -f compose.yaml -f compose.analytics.yaml up -d --build --wait
docker compose run --rm realtime-client
docker compose -f compose.yaml -f compose.analytics.yaml logs analytics-worker
```

Chụp B7 có binding queue Analytics trong exchange `edusubmit.submission.events`. Dừng bằng `docker compose -f compose.yaml -f compose.analytics.yaml down`. BT3 nâng cao chưa áp dụng vào bản cơ bản để các ca PT3/PT4 phản ánh đúng code kế thừa.

## Git và hoàn thiện bài nộp

Đã khởi tạo Git trong thư mục Bài 8 và lưu thay đổi theo các nhóm mã nguồn, Docker, kiểm thử, tài liệu và ảnh chụp. Có thể xem bằng `git log --oneline`. Giữ `.env` trong bài nộp; loại `bin/`, `obj/`, `.tools/`. Nhánh nộp bài là `bai8-dtc235200025` trong fork `dtc235200025-tech/CNTTK23E`, thư mục `Hoàng Tiến Anh - dtc235200025/Bai8`; Pull Request gửi về `PTUDPTK23/CNTTK23E:main`.

Đã có ảnh màn hình và quan sát tương ứng trong bảng trên. B7 ghi nhận Analytics nhận cả submission.received và submission.graded của bài 2511. Bạn có thể xem lại ảnh trước khi đóng gói nộp; không cần đổi tên các ảnh.
