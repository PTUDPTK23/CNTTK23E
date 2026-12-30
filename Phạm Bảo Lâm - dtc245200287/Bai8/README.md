# Bài 8 - Vận hành hệ thống phân tán

Sinh viên: Phạm Bảo Lâm - `dtc245200287`.

## Cấu trúc

- `OpsDemo/`: WebApi gọi BackendWorker, cấu hình phân lớp, health check, retry, idempotency và dừng êm.
- `EduSubmitCompose/`: mã Bài 7 chạy bằng Docker Compose với RabbitMQ, hai API, worker và máy khách SignalR.
- `anh/`: ảnh minh chứng B1-B6, PT1a-PT4 nếu chụp trong lúc thực hành.

## Chạy

```powershell
cd Bai8\OpsDemo
dotnet build
docker compose up -d --build
docker compose ps
```

Gửi các ca trong `OpsDemo/requests.http`. Các cổng: WebApi `5000`, BackendWorker `5100`.

```powershell
docker compose down
cd ..\EduSubmitCompose
dotnet build
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
```

Gửi các ca trong `EduSubmitCompose/requests.http`. Sau ca 4, sửa `@id` theo `submissionId` trả về. Các cổng: Submission.Api `5200`, Notification.Api `5300`, RabbitMQ `5672` và giao diện `15672` (`guest/guest`).

## Giải thích kỹ thuật

- Cấu hình `DEMO_RunMode` và `BackendUrl` trong Compose ghi đè giá trị `appsettings.json`. WebApi nạp lại đối số dòng lệnh để đối số có ưu tiên cao nhất.
- `/health` chỉ kiểm tra tiến trình còn phản hồi; `/health/ready` của WebApi gọi Backend một lần để kiểm tra khả năng làm việc.
- WebApi thử lại tối đa ba lần sau lần gọi đầu, với timeout từng lần 2 giây, toàn chuỗi 15 giây, chờ tăng dần và jitter. Lỗi kéo dài vẫn trả 503.
- `Idempotency-Key` được chuyển từ WebApi tới Backend. Backend lưu kết quả theo khóa nên retry POST sau khi phản hồi bị mất không tạo task thứ hai.
- `docker compose stop` gửi SIGTERM để `DemoWorkerService.StopAsync` xử lý task còn lại; `kill` kết thúc ngay.
- Trong Compose, mỗi container có localhost riêng. Các dịch vụ gọi nhau bằng tên service như `backendworker` và `rabbitmq`.

## Dự đoán trước khi phá thử

| Ca | Dự đoán |
| --- | --- |
| PT1a | Backend tạo task rồi trả 500. WebApi retry POST không có khóa nên cùng job có thể tạo hai task. |
| PT1b | Backend tạo task rồi trả 500. Retry có cùng khóa sẽ trả task cũ, nên job chỉ có một task. |
| PT2 | Dừng Grading.Worker: API vẫn nhận bài và job nằm trong hàng đợi bền; máy khách đợi điểm rồi hết giờ. Bật lại worker sẽ xử lý các job còn chờ. |
| PT3 | Dừng RabbitMQ: hai API vẫn có thể trả `/health`, nhưng việc nộp bài không gửi được job; một số dịch vụ dùng kết nối lâu dài có thể thoát hoặc phải khởi động lại. |
| PT4 | Đặt `localhost` ở worker: worker tìm RabbitMQ trong chính container worker nên kết nối thất bại. |

## Kết quả quan sát

| Ca | Kết quả thực tế | Giải thích |
| --- | --- | --- |
| OpsDemo cơ bản | Hai container healthy. `/api/config` trả `runMode=docker-compose`, `backendUrl=http://backendworker:8080`. WebApi và Backend có hai tên máy khác nhau. Job đầu tiên `28701` tạo task `1`. | Compose cấp tên DNS nội bộ và ghi đè cấu hình mà không sửa mã nguồn. |
| Retry tạm thời | Hai lần Backend trả 503; `/api/status` vẫn 200 sau `2049 ms`. Log có `Thu lai lan 1` và `Thu lai lan 2`. | WebApi thử lại và lần thứ ba thành công. |
| Timeout | Backend chậm 3 giây một lần; `/api/status` trả 200 sau `2278 ms`. | Timeout từng lần là 2 giây, lần thử sau thành công. |
| Lỗi kéo dài | Sau khi bật 10 lỗi 503, `/api/status` trả 503 sau `3970 ms` với thông báo đã thử tối đa 4 lần. | Retry có giới hạn, không che được lỗi kéo dài. |
| PT1a | Job `28702` không có khóa tạo task `2` và `3`; phản hồi WebApi là 201. | Đây là lỗi mất phản hồi sau xử lý (send omission). Backend đã làm việc rồi trả 500; WebApi retry POST, làm trùng tác dụng. |
| PT1b | Job `28703` với khóa `dtc245200287-bai-01` tạo đúng task `4`; phản hồi 200, `replay=true`. | Retry mang cùng khóa; Backend trả kết quả cũ, không tạo task mới. |
| Dừng êm và giết ngay | `stop` ghi `Tam biet!`, đã xử lý 4 task; `kill` cho trạng thái `Exited (137)`. | SIGTERM gọi `StopAsync`; SIGKILL không chờ dọn dẹp. |
| EduSubmit cơ bản | Bốn container chạy, ba container có health check healthy. Máy khách nhận điểm `8` cho bài `28702`. Ca HTTP khác nhận `202 Processing`, sau 3 giây Notification.Api trả `Graded`, `score=8` cho bài `28708`, trong khi Submission.Api vẫn báo `Processing`. | Kết quả chấm đi theo sự kiện sang Notification.Api; Submission.Api không cập nhật lại trạng thái. |
| PT2 | Khi worker dừng, máy khách nộp bài `28703` rồi hết thời gian chờ. Hai bài tiếp theo là `28704`, `28705`. Hàng đợi `edusubmit.grading.jobs` có `messages_ready=3`, `consumers=0`. Sau khi bật lại, worker chấm lần lượt `28703`, `28704`, `28705`; hàng đợi trở về `messages_ready=0`, `consumers=1`. | API vẫn nhận bài khi worker dừng. Hàng đợi bền giữ job, thể hiện lỗi một phần và khả năng xử lý sau khi phục hồi. |
| PT3 | Khi RabbitMQ dừng, POST nộp bài trả 500 nhưng `/health` của Submission.Api vẫn 200; RabbitMQ `Exited (0)`, các dịch vụ .NET vẫn Up. Bật RabbitMQ lại, máy khách nộp bài `28707` và nhận điểm `8`. | `/health` chỉ hỏi tiến trình API. RabbitMQ là phụ thuộc chung; API không gửi được job khi broker vắng mặt. Các kết nối đang chạy đã phục hồi sau khi broker trở lại. Bài POST lỗi lúc broker dừng không vào hàng đợi để chấm. |
| PT4 | Đổi tạm `RabbitMq__HostName` của worker sang `localhost` làm worker `Exited (139)` với `Connection refused` ở `127.0.0.1:5672`. Sau khi đổi lại `rabbitmq`, worker Up. | `localhost` là chính container worker; tên service `rabbitmq` mới trỏ tới broker. Bài 7 chạy trực tiếp trên máy nên `localhost` khi đó trỏ đúng broker đã mở cổng ra máy. |

Thư mục `anh/` có đủ B1-B6 và PT1a-PT4 từ lần chạy thực tế. Ảnh B6 là phản hồi JSON chụp trực tiếp trong Chrome; PT2a và B5-connections là giao diện RabbitMQ Management. Các ảnh lệnh và log được chụp bằng Chrome khi mở tệp văn bản xuất trực tiếp từ chương trình và Docker; tệp `.txt` gốc được giữ cạnh ảnh để đối chiếu. Do công cụ chụp cửa sổ VS Code của máy không kết nối được, các ảnh này thể hiện kết quả thật nhưng không có bố cục VS Code/terminal giống hệt ví dụ trong PDF.

Một số ảnh được chụp sau khi khởi động lại container, nên mã job và submission có thể khác bảng quan sát trước đó; bộ đếm trong ứng dụng được lưu trong bộ nhớ và bắt đầu lại theo MSSV.

## Môi trường kiểm thử

Máy hiện có `Server.exe` giữ cổng `5000` và container Bài 7 giữ `5672/15672`. Khi kiểm thử, OpsDemo được mở thêm cổng tạm `5001`, còn RabbitMQ của EduSubmit dùng cổng tạm `5676/15676` qua tệp Compose override. Các tệp `compose.yaml` chính vẫn dùng cổng `5000`, `5672`, `15672` theo đề. Để chạy trực tiếp cấu hình chính, cần giải phóng các cổng đó.

Nếu giữ các ứng dụng đang chiếm cổng, chạy với tệp `compose.test.yaml` có sẵn:

```powershell
# Trong OpsDemo: đổi @web trong requests.http sang http://localhost:5001 khi gửi ca
docker compose -f compose.yaml -f compose.test.yaml up -d --build

# Trong EduSubmitCompose: giao diện RabbitMQ ở http://localhost:15676
docker compose -f compose.yaml -f compose.test.yaml --profile client build
docker compose -f compose.yaml -f compose.test.yaml up -d
docker compose -f compose.yaml -f compose.test.yaml run --rm realtime-client
```

## Lưu ý

Hệ thống Bài 7 dùng bộ nhớ trong từng tiến trình. Bật lại container có thể làm mất trạng thái API; RabbitMQ lưu các job bền đã gửi vào hàng đợi. Giao diện SignalR chỉ gửi trực tiếp cho máy khách đang theo dõi, nên máy khách cần kết nối trước khi kết quả chấm tới.
