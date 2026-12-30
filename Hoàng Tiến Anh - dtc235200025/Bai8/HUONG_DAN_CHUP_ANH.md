# Hướng dẫn chạy, chụp ảnh và đặt tên Bài 8

**Cập nhật:** đã chụp và đặt đúng tên đủ 14 ảnh trong `anh`. Xem [danh sách ảnh đã chụp](anh/README.md). Các bước bên dưới dùng khi muốn chạy và chụp lại.

Sinh viên: **Hoàng Tiến Anh — dtc235200025** (lấy từ Bài 7). Mã job/bài nộp bắt đầu **2501**, tăng sau mỗi lần gửi; hãy dùng mã thực tế trong phản hồi.

## 1. Chuẩn bị và cách lưu ảnh

1. Mở Docker Desktop và chờ Engine chạy.
2. Mở thư mục `D:\Ky2_year3\PTUD_PhanTan\bai8` bằng VS Code.
3. Extension **REST Client (Huachao Mao)** đã có trên máy. Mở `requests.http`, bấm **Send Request** trên ca cần gửi. Đặt phản hồi bên phải bằng nút mở cạnh bên hoặc `Ctrl+Alt+R` theo phím tắt của extension.
4. Mở 3 terminal PowerShell trong VS Code bằng nút **+**. Dùng **Split Terminal** khi cần hai cửa sổ cùng xuất hiện trong ảnh.
5. Trước mỗi ảnh, giữ rõ MSSV trong JSON/log/tên container; chụp cả đồng hồ trên taskbar theo yêu cầu PDF. Bấm `Win+Shift+S`, chọn vùng đủ nội dung, mở ảnh vừa chụp rồi `Ctrl+S`, lưu vào thư mục **anh**. Nếu công cụ tự lưu vào Pictures\Screenshots, mở File Explorer, chọn đúng ảnh, bấm **F2**, đổi tên và chuyển vào `bai8\anh`.
6. Bật **View → Show → File name extensions** trong Explorer; tránh tên `B1.png.png`. Dùng PNG và tên đúng bảng cuối file.

Các lệnh dưới đây chạy trong terminal VS Code của bạn. Chờ từng lệnh kết thúc; thấy lỗi thì dừng để kiểm tra, không tiếp tục chụp kết quả sai.

## 2. B1 — hai tiến trình chạy trực tiếp

Terminal 1:

```powershell
cd D:\Ky2_year3\PTUD_PhanTan\bai8\OpsDemo
docker compose down
dotnet run --project src/BackendWorker
```

Terminal 2:

```powershell
cd D:\Ky2_year3\PTUD_PhanTan\bai8\OpsDemo
dotnet run --project src/WebApi
```

Mở `OpsDemo/requests.http`, gửi **ca 4**. Phải thấy **200**, `student: dtc235200025`, trường `webapi` và `backend.backend` cùng tên máy thật. Chụp hai terminal đang chạy và JSON phản hồi, lưu **B1.png**.

Sau khi lưu B1, nhấn **Ctrl+C ở cả hai terminal** để trả cổng 5000, 5100 cho Docker.

## 3. B2 — OpsDemo trong Docker

```powershell
cd D:\Ky2_year3\PTUD_PhanTan\bai8\OpsDemo
docker compose up -d --build --wait
docker compose ps
```

Gửi **ca 3** trong `OpsDemo/requests.http`: phải có `runMode: docker-compose`, `backendUrl: http://backendworker:8080`. Chụp phản hồi và terminal có hai container `opsdemo-dtc235200025-...` healthy, lưu **B2.png**.

## 4. B3 — retry khi Backend lỗi tạm thời

Một terminal chạy:

```powershell
docker compose logs -f --tail 10 webapi
```

Gửi **ca 5**, rồi gửi **ca 6 đúng một lần**. Ca 6 phải **200**, `elapsedMs > 1000`; log có `[dtc235200025] Thu lai lan 1` và `Thu lai lan 2`, lý do `HTTP 503`. Chụp phản hồi ca 6 và hai dòng log, lưu **B3.png**.

`Ctrl+C` ở terminal xem log chỉ ngừng xem, không tắt container. Nếu cần làm lại B3, gửi lại ca 5 trước mỗi lần ca 6.

Có thể kiểm tra thêm: **7 → 8** cho timeout; **9 → 10** cho lỗi kéo dài; gửi **ca 11** để xóa lỗi sau đó.

## 5. PT1a, PT1b — mất phản hồi, có và không có khóa

Đọc dự đoán trong README, sửa theo suy nghĩ của bạn **trước khi thử**.

**PT1a:** gửi lần lượt **11 → 12 → 13 → 16**. Ghi lại `jobId` của ca 13. Trong ca 16 phải thấy **hai task cùng jobId** đó. Chụp phản hồi ca 13 và danh sách task (có thể mở hai tab phản hồi rồi chia đôi), lưu **PT1a.png**.

**PT1b:** đổi giá trị `Idempotency-Key` ở ca 15 thành một khóa **chưa dùng**, ví dụ `dtc235200025-bai-02`, rồi gửi **14 → 15 → 16**. Ca 15 có `backend.replay: true`; danh sách chỉ thêm **một task** cho job này. Chụp phản hồi và danh sách, lưu **PT1b.png**.

Không gửi lại ca 13 vô tình: mỗi lần gửi tạo job khác. Khóa cũ của ca 15 vẫn nhớ trong RAM đến khi Backend khởi động lại.

Thử dừng êm/giết ngay theo O11 khi muốn bổ sung README:

```powershell
docker compose stop backendworker
docker compose logs --tail 20 backendworker
docker compose start backendworker
docker compose kill backendworker
docker compose ps -a
docker compose start backendworker
```

`stop` có log `Tam biet!`; `kill` thường có exit code 137, không chạy đoạn dừng êm. Dữ liệu OpsDemo ở RAM, khởi động lại sẽ mất task và khóa cũ.

Xong phần OpsDemo:

```powershell
docker compose down
```

## 6. B4 — chạy EduSubmit

```powershell
cd D:\Ky2_year3\PTUD_PhanTan\bai8\EduSubmitCompose
docker compose --profile client build
docker compose up -d --wait
docker compose ps
```

Chụp terminal có **4 container**: RabbitMQ, Submission.Api, Notification.Api healthy; Grading.Worker Up. Cột PORTS phải thấy 5200, 5300, 5672, 15672. Lưu **B4.png**. `realtime-client` chạy theo profile nên không nằm trong 4 container này.

Nếu 5672/15672 bị chiếm: `docker ps` để xác định container bài cũ. Chỉ dừng đúng container cũ bạn nhận ra, rồi chạy lại lệnh up.

## 7. B5 — máy khách trong container và RabbitMQ

```powershell
docker compose run --rm realtime-client
```

Terminal phải có: kết nối `http://notification-api:8080/hubs/submissions`, nộp bài `Processing`, theo dõi, cuối cùng **SignalR ... da cham xong, score=...**.

Mở **http://localhost:15672**, đăng nhập **guest / guest**, chọn tab **Connections**. Phải có `Grading.Worker-dtc235200025`, `Notification.Api-dtc235200025`; góc trên phải có `rabbit@rmq-dtc235200025`. Kết nối Submission.Api mở theo yêu cầu rồi đóng nên có thể không còn trong danh sách.

Đặt trình duyệt cạnh terminal, chụp cả kết quả nhận điểm và Connections, lưu **B5.png**.

## 8. B6 — nhận kết quả bằng HTTP

Mở `EduSubmitCompose/requests.http`:

1. Gửi ca **1, 2, 3** để kiểm tra hai health và tên máy container.
2. Gửi **ca 4**, lấy `submissionId` từ phản hồi 202.
3. Sửa dòng **@id = ...** đầu file thành mã vừa nhận, `Ctrl+S`.
4. Đợi khoảng 3 giây, gửi **ca 5**. Phải **200**, `status: Graded`, `studentId: dtc235200025`, có `score`.
5. Chụp file requests bên trái và phản hồi ca 5 bên phải, lưu **B6.png**.

Ca 6 vẫn `Processing` là đúng luồng Bài 7: kết quả đi đến Notification.Api, không quay về Submission.Api. Ca 7 phải 404, ca 8 cố ý JSON hỏng nên phải 400.

## 9. PT2 — dừng rồi bật worker

Đứng tại `EduSubmitCompose`:

```powershell
docker compose stop grading-worker
docker compose run --rm --no-deps realtime-client
```

Chờ đủ 15 giây để client báo quá thời gian. **Phải có --no-deps**, nếu thiếu Compose sẽ tự bật worker và phá hỏng thí nghiệm.

Gửi **ca 4 thêm hai lần**. Trình duyệt RabbitMQ → **Queues and Streams** (hoặc Queues) → hàng **edusubmit.grading.jobs**. Chờ số cập nhật: Ready tăng, Consumers = 0. Chụp bảng và terminal client timeout, lưu **PT2a.png**.

```powershell
docker compose start grading-worker
```

Chờ khoảng 10 giây rồi:

```powershell
docker compose logs --tail 40 grading-worker
```

Chụp log có ba mã bài nộp, thời gian và điểm, lưu **PT2b.png**. Queue phải giảm về 0. Client cũ đã thoát nên không tự hiện điểm về sau; dùng ca 5 với mã của bài cần xem.

## 10. PT3 — dừng rồi bật RabbitMQ

```powershell
docker compose stop rabbitmq
```

Gửi **ca 9**, ghi lại HTTP status và nội dung thật. Gửi **ca 1** để kiểm tra liveness. Sau đó:

```powershell
docker compose ps -a
```

Chụp hai phản hồi và bảng container, lưu **PT3a.png**. Bản cơ bản giữ nghiệp vụ Bài 7: gửi lúc broker tắt có thể trả **500**, trong khi `/health` vẫn **200**. Không điền 503 nếu màn hình thực tế là 500.

```powershell
docker compose start rabbitmq
```

Chờ 25–30 giây để broker và kết nối tự phục hồi, rồi:

```powershell
docker compose run --rm realtime-client
```

Chụp bài mới nhận được điểm, lưu **PT3b.png**. Nếu không tự phục hồi, ghi lại hiện tượng và log **trước khi** restart thủ công; điều này cũng là kết quả cần giải thích. Bản Bài 7 chỉ lưu submission sau khi publish thành công, nên lần publish thất bại không có bản ghi Processing.

## 11. PT4 — cấu hình localhost sai trong container

Trong `EduSubmitCompose/compose.yaml`, tìm **đúng khối grading-worker**, chỉ sửa dòng:

```yaml
      RabbitMq__HostName: localhost
```

Lưu file rồi:

```powershell
docker compose up -d
docker compose ps -a
docker compose logs --tail 35 grading-worker
```

Chờ 5 giây nếu cần. Chụp dòng cấu hình đã sửa, bảng `ps -a` và lỗi kết nối worker, lưu **PT4.png**.

**Khôi phục ngay:** sửa lại `RabbitMq__HostName: rabbitmq`, lưu rồi:

```powershell
docker compose up -d --wait
docker compose ps
```

Worker phải Up. Không nộp bài còn `localhost` ở phần cấu hình worker trong Compose.

## 12. B7 tùy chọn — BT4 thêm Analytics.Worker

Đã có Dockerfile và tệp Compose bổ sung, sử dụng đúng Analytics.Worker của Bài 7:

```powershell
docker compose -f compose.yaml -f compose.analytics.yaml up -d --build --wait
docker compose run --rm realtime-client
docker compose -f compose.yaml -f compose.analytics.yaml logs --tail 20 analytics-worker
```

RabbitMQ → **Exchanges** → **edusubmit.submission.events** → **Bindings**, thấy queue Analytics có binding. Chụp kèm log Analytics có MSSV, lưu **B7.png**. Bản cơ bản vẫn chỉ có 4 container để B4 đúng mẫu.

Khi xong:

```powershell
docker compose -f compose.yaml -f compose.analytics.yaml down
```

## 13. Tên ảnh và đóng gói nộp

| Tên đúng trong thư mục anh | Nội dung |
|---|---|
| B1.png | Hai tiến trình dotnet run + ca 4 |
| B2.png | OpsDemo ps healthy + ca 3 |
| B3.png | Ca 6 + log hai lần retry |
| B4.png | EduSubmit ps: 4 container, 3 healthy |
| B5.png | Client nhận SignalR + Connections RabbitMQ |
| B6.png | Ca 5: Graded và MSSV |
| PT1a.png | Không khóa: hai task cùng job |
| PT1b.png | Có khóa: một task, replay true |
| PT2a.png | Worker tắt: client timeout và Ready/Consumers |
| PT2b.png | Worker bật lại: log chấm các bài chờ |
| PT3a.png | Broker tắt: ca 9 + ca 1 + ps |
| PT3b.png | Broker bật lại: bài mới nhận điểm |
| PT4.png | localhost sai + ps -a + log |
| B7.png | Tùy chọn: Analytics và bindings |

Sau khi chụp: cập nhật kết quả thực tế và giải thích trong README. Có thể đổi tên **bản sao thư mục để nộp** thành `Hoang Tien Anh - dtc235200025\Bai8`, giữ nguyên `OpsDemo`, `EduSubmitCompose`, `anh`, README và hướng dẫn. Không đổi tên service, csproj, MSSV hay file .env.

Để đường dẫn trong terminal có họ tên/MSSV như PDF, bạn có thể đóng VS Code và chuyển cả thư mục vào cấu trúc trên **trước khi bắt đầu chụp**; khi đó thay đường dẫn `cd` trong hướng dẫn theo vị trí mới. Khi đổi tên có dấu cách, luôn đặt đường dẫn trong dấu ngoặc kép.

Không đưa `bin`, `obj`, `.tools` vào ZIP. Giữ `.env` vì chứa MSSV. Bộ ảnh trong `anh` đã được chụp từ màn hình chạy thật, có thể dùng trực tiếp cho bài nộp.
