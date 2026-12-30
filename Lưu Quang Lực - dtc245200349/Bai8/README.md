# Bài 8 · Vận hành ứng dụng phân tán với Docker Compose

**Lưu Quang Lực · dtc245200349 · CNTT K23E**

## Cách chạy

Dùng .NET 10, Docker Desktop chạy Linux containers và REST Client của VS Code. Các lệnh dưới đây chạy từ thư mục tương ứng. Giữ tệp `.env` bên cạnh mỗi `compose.yaml`. Cần để trống các cổng 5000, 5100, 5200, 5300, 5672 và 15672.

### OpsDemo

1. Vào `OpsDemo`, chạy `dotnet build`. Mở hai terminal tại đây, chạy lần lượt `dotnet run --project src/BackendWorker` và `dotnet run --project src/WebApi`. Gửi ca 4 trong [requests.http](OpsDemo/requests.http).
2. Dừng cả hai bằng Ctrl+C trước khi dùng lại cổng. Chạy `docker compose up -d --build --wait` và `docker compose ps`.
3. Gửi ca 1–11 theo thứ tự. Ca 5, 7, 9 bật lỗi cho ca kế tiếp. Ca 11 tắt mô phỏng. Xem `docker compose logs -f webapi`. Dùng Ctrl+C để ngừng xem log.
4. Chạy 12 → 13 → 16 rồi 14 → 15 → 16 để đếm task theo job. Dùng khóa mới nếu lặp thí nghiệm trên cùng tiến trình. Ca 17 gửi JSON hỏng, ca 18 tạo job bình thường.
5. Thử `docker compose stop backendworker`, gọi lại ca 1 và 2. Sau đó `docker compose start backendworker`, đợi worker chạy rồi `docker compose kill backendworker`. Kết thúc bằng `docker compose down`.

### EduSubmitCompose

1. Vào `EduSubmitCompose`. Chạy `docker compose up -d --build --wait` và `docker compose --profile client build`. Kiểm tra `docker compose ps`. Mở [RabbitMQ Management](http://localhost:15672) bằng tài khoản thực hành guest / guest.
2. Chạy `docker compose run --rm realtime-client`. Dịch vụ chấm phát sự kiện, Notification.Api lưu kết quả và gửi SignalR vào nhóm theo mã bài.
3. Mở [requests.http](EduSubmitCompose/requests.http), chạy ca 1–4, thay `@id` bằng mã nhận được ở ca 4. Đợi khoảng 3 giây rồi gửi ca 5–8. Ca 9 chỉ chạy khi dừng RabbitMQ. Bộ đếm mã bắt đầu từ 34901, có thể khởi động lại từ đầu khi tạo lại API.
4. BT4 dùng `docker compose --profile analytics up -d --build analytics-worker`. Gửi ca 4 rồi xem `docker compose logs analytics-worker` và mục Bindings của exchange `edusubmit.submission.events`.
5. Dừng bằng `docker compose --profile analytics down`. Dữ liệu lưu trong RAM không được giữ qua lần khởi động mới. Queue bền không thay thế volume lưu dữ liệu khi xóa container.

## Kết quả chạy

Ảnh B6 chụp trực tiếp VS Code. Các ảnh khác chụp trang hiển thị nhật ký PowerShell của lần chạy, kèm ảnh RabbitMQ Management ở B5, B7 và PT2a. Thời gian trong container là UTC, máy dùng UTC+7. B1 chạy lại sau khi chỉnh tên giá trị RunMode mặc định.

| Mốc | Thao tác và kết quả | Ảnh |
|---|---|---|
| B1 | Chạy hai tiến trình .NET. Ca 4 trả 200 trong 272 ms, BackendWorker có PID 1948. | ![B1](anh/B1.png) |
| B2 | Hai container healthy. Ca 3 cho thấy DEMO_RunMode ghi đè cấu hình tệp thành docker-compose. Địa chỉ nội bộ là http://backendworker:8080. | ![B2](anh/B2.png) |
| B3 | Ca 5 bật hai lỗi 503. Ca 6 trả 200 sau 2690 ms, hai lần chờ là 1055 ms và 1562 ms. | ![B3](anh/B3.png) |
| B4 | Bốn dịch vụ chạy. Hai API và RabbitMQ có healthcheck. Worker không mở cổng HTTP. | ![B4](anh/B4.png) |
| B5 | Client nộp 34901 lúc 02:07:08, nhận điểm 8 lúc 02:07:10. Connections cho thấy tên hai kết nối mang MSSV. | ![B5](anh/B5.png) |
| B6 | REST Client đọc 34901, HTTP 200, Graded, điểm 8. Lần POST riêng tạo 34902, ca 5 cũng trả Graded trong khi ca 6 ở Submission.Api vẫn Processing. Chỉ Notification.Api nhận sự kiện chấm. | ![B6](anh/B6.png) |
| B7 · BT4 | Analytics nhận cả submission.received và submission.graded của 34908 qua queue riêng. Sau hai giây, bộ đếm đổi từ 1 nhận, 0 chấm sang 1 nhận, 1 chấm. | ![B7](anh/B7.png) |

**Các ca còn lại.** OpsDemo giới hạn 2 giây mỗi lần gọi, 15 giây toàn chuỗi và tối đa 3 lần thử lại với thời gian chờ tăng dần có jitter. Ca 8 vượt qua một lần chậm 3 giây và trả 200 sau 3734 ms. Ca 10 trả 503 khi lỗi kéo dài. Ca 11 trả 204. Ca 17 trả 400 và ca 18 trả 201 với job 34903. Khi BackendWorker dừng, WebApi còn sống (200) nhưng chưa sẵn sàng (503). SIGTERM cho phép xử lý nốt 3 task, tổng 4 task. SIGKILL làm tiến trình thoát mã 137. EduSubmit trả 404 cho bài 99999 và 400 khi JSON hỏng.

## Bảng phá thử

Dự đoán được ghi trong commit đầu tiên của nhánh trước khi chạy các ca.

| Ca | Thao tác | Dự đoán | Kết quả thấy | Ảnh | Giải thích |
|---|---|---|---|---|---|
| PT1a | Ca 12, 13 rồi 16. | Một job tạo hai task. | HTTP 201, job 34901 có task 1 và 2, replay=false. | ![PT1a](anh/PT1a.png) | Backend đã ghi task 1 rồi giả lập mất phản hồi bằng 500. WebApi gửi lại POST. Thiếu khóa nên backend ghi thêm task 2. |
| PT1b | Ca 14, 15 rồi 16, dùng khóa dtc245200349-bai-01. | Một task cho job mới. | HTTP 200, job 34902 có một task 3, replay=true. Tổng cộng 3 task cho hai job. | ![PT1b](anh/PT1b.png) | Lần sau tra lại khóa dưới lock và trả kết quả cũ. Bảng khóa lưu trong RAM nên chỉ có hiệu lực trong vòng đời tiến trình. |
| PT2 | Stop grading-worker, chạy `docker compose run --rm --no-deps realtime-client`, gửi ca 4 hai lần, start lại worker. | Client hết hạn, ba bài chờ rồi được chấm. | Client 34903 hết 15 giây. Queue Ready=3, Consumers=0. Bật lại, 34903, 34904, 34905 được chấm lần lượt lúc 02:11:12, 14, 16. Ready=0 và Consumers=1. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) | Lỗi một phần. API và broker còn chạy. Queue bền giữ các job persistent trong khi thiếu consumer. Một worker lấy từng job với prefetch 1. Client đã thoát nên không còn nhận SignalR. |
| PT3 | Stop rabbitmq, gửi ca 9 và 1, xem ps -a, start rabbitmq, đợi sẵn sàng rồi chạy lại client. | Không gửi được bài mới dù API còn sống. Bài sau khi phục hồi sẽ được chấm. | POST trả 500, health trả 200. Bài 34906 vẫn Processing. Sau khi bật broker, 34907 nhận 8 điểm qua SignalR trong 2 giây. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) | API tạo bản ghi trước khi publish. Broker tắt nên không có job để chấm bù. Health chỉ kiểm tra API. Các kết nối dài hạn tự phục hồi trong lần thử này, API mở kết nối mới khi nộp. |
| PT4 | Tạm đặt RabbitMq__HostName của grading-worker thành localhost, chạy lại Compose và xem ps -a cùng logs. | Worker không kết nối được. | Worker thoát 139, BrokerUnreachableException, Connection refused tại 127.0.0.1:5672. Sau khi trả về rabbitmq, bài 34908 được chấm. | ![PT4](anh/PT4.png) | Worker tìm broker bên trong chính container của nó. Compose phân giải tên rabbitmq tới container broker cùng mạng. |

## Ba câu giải thích

### 1. Image khác container ở điểm nào?

Image là mẫu đóng gói mã và môi trường chạy. Container là một phiên bản được tạo từ image, có tiến trình, mạng và trạng thái riêng. Ví dụ image submission-api có ID e6b4fdec3156. Compose khởi chạy container edusubmit-dtc245200349-submission-api-1 từ image này, ánh xạ 5200 sang 8080. Image realtime-client vẫn tồn tại sau khi lệnh run --rm kết thúc. Vì vậy bảng ps ở B4 có bốn container dù đã build thêm các image cho hai profile.

~~~text
> docker images --format 'table {{.Repository}}\t{{.Tag}}\t{{.ID}}' | Select-String 'edusubmit/|REPOSITORY|opsdemo-' | ForEach-Object Line
REPOSITORY                                           TAG                     IMAGE ID
edusubmit/submission-api                             bai8                    e6b4fdec3156
edusubmit/realtime-client                            bai8                    a7c17b9a9c6f
edusubmit/notification-api                           bai8                    b13f65fe6dc8
edusubmit/grading-worker                             bai8                    3e9817b9312e
edusubmit/analytics-worker                           bai8                    de6dd57a6c35
opsdemo-dtc245200349-webapi                          latest                  ffc500a745ea
opsdemo-dtc245200349-backendworker                   latest                  8f0744ac4a70
> docker compose ps -a --format 'table {{.Name}}\t{{.Status}}\t{{.Ports}}'
NAME                                        STATUS                    PORTS
edusubmit-dtc245200349-grading-worker-1     Up 28 seconds
edusubmit-dtc245200349-notification-api-1   Up 29 seconds (healthy)   0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp
edusubmit-dtc245200349-rabbitmq-1           Up 48 seconds (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
edusubmit-dtc245200349-submission-api-1     Up 29 seconds (healthy)   0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp
~~~

### 2. Vì sao đặt RabbitMq__HostName thành rabbitmq?

Ở Bài 7 tiến trình chạy trên máy thật, nên localhost đi tới cổng 5672 đã công bố ra máy. Trong PT4, localhost của grading-worker là chính worker. Log cho thấy 127.0.0.1:5672 từ chối kết nối. Tên service rabbitmq được DNS của Compose phân giải trên mạng chung. Hai dấu gạch dưới biểu diễn phân cấp cấu hình .NET, tương ứng RabbitMq:HostName. Worker đọc trực tiếp biến môi trường này.

### 3. Vì sao một job tạo hai task và khóa sửa được gì?

PT1a mô phỏng lỗi bỏ sót khi gửi phản hồi (send omission) bằng HTTP 500 sau khi xử lý. Phía gọi không biết task 1 của job 34901 đã được ghi nên thử lại, sinh task 2. PT1b giữ cùng khóa trong hai lần gửi của job 34902. Backend trả lại task 3 thay vì tạo task 4. Tác dụng phụ chỉ xảy ra một lần dù có nhiều lần gọi. Nếu cần duy trì tính lũy đẳng qua nhiều bản sao dịch vụ, cần kho khóa bền dùng chung.

