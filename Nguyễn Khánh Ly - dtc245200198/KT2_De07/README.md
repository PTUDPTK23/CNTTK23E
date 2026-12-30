# Bài kiểm tra số 2 — Mã đề 07: Điều chuyển sách

Hệ thống phân tán điều chuyển sách sử dụng **.NET 10**, **gRPC** và **RabbitMQ** (`RabbitMQ.Client` 7.1.2).

---

## 1. Giới thiệu bài toán

Thủ thư cần gửi yêu cầu điều chuyển một số lượng bản sách thuộc cùng một đầu sách sang kho lưu trữ:
- **Client** gửi yêu cầu gồm mã đầu sách (`bookId`) và số bản sách (`quantity`) tới **Server** qua gRPC unary RPC `TransferBooks` với thời hạn chờ (deadline) tối đa **3 giây**.
- **Server** kiểm tra tính hợp lệ của dữ liệu (`bookId` không rỗng/chỉ chứa khoảng trắng, `quantity >= 1`). Nếu không hợp lệ, trả lỗi gRPC `InvalidArgument` và **không** gửi thông điệp sang RabbitMQ.
- Nếu hợp lệ, **Server** sinh mã phiếu duy nhất bằng `Guid`, đóng gói JSON (`ticketId`, `bookId`, `quantity`), gửi vào hàng đợi `library.transfers` của **RabbitMQ**, đợi thao tác gửi hoàn tất rồi mới trả `ticketId` về cho **Client**.
- **Worker** chạy độc lập với Server, kết nối trực tiếp RabbitMQ, tự khai báo queue `library.transfers`, lắng nghe liên tục với cơ chế xác nhận thủ công (`autoAck = false`), in thông tin phiếu ra Console và chỉ gửi **ACK** sau khi xử lý xong. Nếu gặp thông điệp JSON lỗi, Worker bắt `JsonException` và từ chối bằng **NACK** với `requeue = false` để tiếp tục nhận các thông điệp kế tiếp.

---

## 2. Kiến trúc Client – gRPC Server – RabbitMQ – Worker

```text
+-------------------+       gRPC (HTTP/2, unary)        +------------------------+
|  Client (Console) | --------------------------------> |  Server (gRPC HTTP/2)  |
|  Deadline = 3s    | <-------------------------------- |  http://localhost:5057 |
+-------------------+     TransferBooksReply(ticketId)  +------------------------+
                                                                    |
                                                JSON UTF-8          |
                                                Default Exchange "" |
                                                RoutingKey:         |
                                                library.transfers   v
+-------------------+       BasicConsumeAsync           +------------------------+
| Worker (Host)     | <-------------------------------- |   RabbitMQ Broker      |
| autoAck = false   | --------------------------------> |   localhost:5672       |
| ACK / NACK        |     BasicAckAsync / BasicNack     |   Queue (durable):     |
+-------------------+     (requeue = false)             |   library.transfers    |
                                                        +------------------------+
```

---

## 3. Cấu trúc solution

Thư mục gốc chứa solution: `Test02Starter.slnx`

```text
Test02Starter/
├── Test02Starter.slnx
├── NuGet.Config
├── README.md
├── offline-feed/
│
├── Protos/
│   └── transfer.proto              # Hợp đồng gRPC dùng chung cho Client và Server
│
├── Client/
│   ├── Client.csproj
│   └── Program.cs                  # Ứng dụng console gọi gRPC TransferBooks (deadline 3s)
│
├── Server/
│   ├── Server.csproj
│   ├── Program.cs                  # Cấu hình Kestrel HTTP/2, AddGrpc(), MapGrpcService()
│   ├── appsettings.json
│   ├── Models/
│   │   └── TransferMessage.cs      # Model thông điệp JSON điều chuyển sách
│   └── Services/
│       ├── RabbitMqOptions.cs      # Cấu hình kết nối RabbitMQ
│       ├── RabbitMqPublisher.cs    # Quản lý IConnection/IChannel và gửi JSON qua RabbitMQ
│       └── TransferService.cs      # Kế thừa Transfer.TransferBase, validate + tạo Guid + publish
│
└── Worker/
    ├── Worker.csproj
    ├── Program.cs                  # Host chạy dịch vụ nền WorkerService
    ├── WorkerService.cs            # Consumer RabbitMQ độc lập (autoAck=false, manual ACK/NACK)
    ├── RabbitMqOptions.cs          # Cấu hình kết nối RabbitMQ
    ├── appsettings.json
    └── Models/
        └── TransferMessage.cs      # Model JSON giải mã từ queue library.transfers
```

---

## 4. Các package sử dụng

Tất cả các gói sử dụng trực tiếp từ thư mục `offline-feed/` thông qua `NuGet.Config` (không cần tải từ Internet):

| Project | TargetFramework | Package / FrameworkReference | Phiên bản |
| :--- | :--- | :--- | :--- |
| **Client** | `net10.0` | `Grpc.Net.Client` | `2.66.0` |
| | | `Google.Protobuf` | `3.28.2` |
| | | `Grpc.Tools` | `2.66.0` |
| **Server** | `net10.0` | `Grpc.AspNetCore` | `2.64.0` |
| | | `RabbitMQ.Client` | `7.1.2` |
| **Worker** | `net10.0` | `Microsoft.AspNetCore.App` (FrameworkReference) | `.NET 10` |
| | | `RabbitMQ.Client` | `7.1.2` |

---

## 5. Cách kiểm tra RabbitMQ

Hệ thống mặc định kết nối tới RabbitMQ tại `localhost:5672` với tài khoản mặc định `guest` / `guest`.

Kiểm tra nhanh trong PowerShell xem cổng AMQP `5672` và giao diện quản trị `15672` đã mở chưa:

```powershell
Test-NetConnection -ComputerName localhost -Port 5672
Test-NetConnection -ComputerName localhost -Port 15672
```

Hoặc kiểm tra trạng thái service / quản trị:
- Truy cập RabbitMQ Management UI (nếu plugin `rabbitmq_management` đang bật): `http://localhost:15672` (tài khoản `guest` / `guest`).
- Hoặc chạy lệnh kiểm tra service RabbitMQ trên Windows:

```powershell
Get-Service RabbitMQ
```

---

## 6. Cách restore và build

Mở terminal tại thư mục chứa `Test02Starter.slnx` (thư mục `Test02Starter\Test02Starter` nếu giải nén có hai lớp thư mục) và chạy:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

---

## 7. Cách chạy Worker

Worker có thể khởi động **trước** hoặc **sau** khi chạy Server gRPC:

```powershell
dotnet run --project Worker/Worker.csproj --no-build
```

Khi kết nối thành công, Worker hiển thị:

```text
[WORKER] Đã kết nối RabbitMQ (localhost:5672) và đang lắng nghe queue 'library.transfers' (autoAck=false)...
```

---

## 8. Cách chạy Server

Mở một cửa sổ terminal mới tại thư mục chứa `Test02Starter.slnx` và chạy:

```powershell
dotnet run --project Server/Server.csproj --no-build
```

Server mặc định lắng nghe **HTTP/2** tại `http://localhost:5057`.

---

## 9. Cách chạy Client

Mở cửa sổ terminal thứ ba tại thư mục chứa `Test02Starter.slnx`. Client hỗ trợ cả **truyền tham số dòng lệnh** và **nhập tương tác qua Console**:

**Cách 1 — Truyền tham số dòng lệnh (`bookId` và `quantity`):**

```powershell
dotnet run --project Client/Client.csproj --no-build -- BOOK001 5
```

**Cách 2 — Nhập trực tiếp từ Console:**

```powershell
dotnet run --project Client/Client.csproj --no-build
```

Sau đó nhập lần lượt `bookId` và `quantity` khi được hỏi.

*(Tùy chọn đổi địa chỉ server bằng `--url http://localhost:<port>` hoặc biến môi trường `GRPC_SERVER_URL`.)*

---

## 10. Ví dụ dữ liệu hợp lệ

Chạy Client với `bookId = BOOK001`, `quantity = 5`:

```powershell
dotnet run --project Client/Client.csproj --no-build -- BOOK001 5
```

**Kết quả tại Client:**

```text
Điều chuyển sách thành công!
Mã phiếu (TicketId): 4e811d7c-d07f-4c2e-a7d1-80413f0ea196
```

**Kết quả tại Worker (cùng mã phiếu):**

```text
[TRANSFER] TicketId: 4e811d7c-d07f-4c2e-a7d1-80413f0ea196, BookId: BOOK001, Quantity: 5
```

---

## 11. Ví dụ dữ liệu không hợp lệ

Các trường hợp dữ liệu không hợp lệ được Server kiểm tra trước khi gửi vào RabbitMQ và trả về `StatusCode.InvalidArgument`:

1. **`bookId` rỗng hoặc chỉ chứa khoảng trắng** (chạy tương tác rồi nhấn Enter hoặc nhập toàn dấu cách khi hỏi `bookId`, hoặc chạy qua `Client.exe "" 5`):

```powershell
.\Client\bin\Debug\net10.0\Client.exe "" 5
```

Kết quả Client:
```text
[LỖI - DỮ LIỆU KHÔNG HỢP LỆ] Dữ liệu gửi lên không hợp lệ (InvalidArgument). Chi tiết: Mã đầu sách (bookId) không được để trống hoặc chỉ chứa khoảng trắng.
```

2. **`quantity = 0` hoặc `quantity < 1`:**

```powershell
dotnet run --project Client/Client.csproj --no-build -- BOOK001 0
dotnet run --project Client/Client.csproj --no-build -- BOOK001 -5
```

Kết quả Client:
```text
[LỖI - DỮ LIỆU KHÔNG HỢP LỆ] Dữ liệu gửi lên không hợp lệ (InvalidArgument). Chi tiết: Số bản sách (quantity) phải lớn hơn hoặc bằng 1.
```

Trong tất cả các trường hợp trên, **Worker không nhận được thông điệp nào** vì Server từ chối trước khi publish sang RabbitMQ.

---

## 12. Cách kiểm tra deadline

Client đặt thời hạn chờ `deadline: DateTime.UtcNow.AddSeconds(3)` cho mỗi lời gọi `TransferBooksAsync`.

Để kiểm tra thực tế tình huống quá hạn 3 giây:
1. Tạm thêm `await Task.Delay(TimeSpan.FromSeconds(4));` vào đầu hàm `TransferBooks` trong `Server/Services/TransferService.cs` (sau bước kiểm tra đầu vào).
2. Build lại Server và chạy Client:
   ```powershell
   dotnet run --project Client/Client.csproj --no-build -- BOOK003 1
   ```
3. Sau khoảng 3 giây, Client bắt `RpcException` với `StatusCode.DeadlineExceeded` và hiển thị:
   ```text
   [LỖI - HẾT THỜI GIAN CHỜ] Yêu cầu vượt quá thời hạn 3 giây (DeadlineExceeded).
   ```
4. **Lưu ý:** Xóa dòng `Task.Delay` sau khi kiểm tra xong và build lại Server.

---

## 13. Cách kiểm tra ACK/NACK

Worker cấu hình `prefetchCount = 1` và `autoAck = false`:
- **Thông điệp hợp lệ:** Worker giải mã UTF-8, deserialize JSON, kiểm tra dữ liệu, ghi dòng `[TRANSFER] ...` ra Console rồi mới gọi `BasicAckAsync`.
- **Thông điệp JSON sai cú pháp:** Để kiểm thử, có thể gửi một chuỗi JSON lỗi trực tiếp vào queue `library.transfers` qua RabbitMQ Management UI (`http://localhost:15672` → Queues → `library.transfers` → Publish message, ví dụ payload `{"ticketId": "bad-json", "bookId": `) hoặc qua HTTP API:

```powershell
$auth = "Basic " + [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("guest:guest"))
$body = '{"properties":{"content_type":"application/json"},"routing_key":"library.transfers","payload":"{\"ticketId\": \"bad-json\", \"bookId\": ","payload_encoding":"string"}'
Invoke-RestMethod -Uri "http://localhost:15672/api/exchanges/%2F/amq.default/publish" -Method Post -Headers @{ Authorization = $auth } -ContentType "application/json" -Body $body
```

**Kết quả tại Worker:**
- Worker bắt `JsonException`, in thông báo lỗi ra stderr và gọi `BasicNackAsync(..., multiple: false, requeue: false)` để loại bỏ thông điệp lỗi (không lặp vô hạn trong queue).
- Worker **không bị dừng**, tiếp tục nhận và xử lý bình thường các phiếu hợp lệ gửi sau đó.

---

## 14. Bảng đối chiếu đủ 10 yêu cầu đề thi

| Yêu cầu | Nội dung đề thi | Vị trí cài đặt trong solution | Trạng thái |
| :---: | :--- | :--- | :---: |
| **1** | Định nghĩa tệp `.proto` dùng chung cho Client & Server, RPC unary `TransferBooks` (`bookId`, `quantity` -> `ticketId`), package & namespace thống nhất. | `Protos/transfer.proto`, `Client/Client.csproj`, `Server/Server.csproj` | Đạt |
| **2** | Cấu hình Server sinh lớp cơ sở từ `.proto`, lớp `TransferService` kế thừa `Transfer.TransferBase`, đăng ký `AddGrpc()`, ánh xạ `MapGrpcService<TransferService>()`, chạy độc lập trên localhost qua HTTP/2. | `Server/Server.csproj`, `Server/Services/TransferService.cs`, `Server/Program.cs` | Đạt |
| **3** | Client Console nhận `bookId` và `quantity` từ dòng lệnh hoặc Console, tạo `GrpcChannel`, dùng `Transfer.TransferClient` gọi `TransferBooks`, hiển thị `ticketId` Server trả về. | `Client/Program.cs` | Đạt |
| **4** | Server kiểm tra `bookId` không null/rỗng/khoảng trắng và `quantity >= 1`; sai trả `RpcException(StatusCode.InvalidArgument)` và không gửi RabbitMQ. | `Server/Services/TransferService.cs` | Đạt |
| **5** | Với request hợp lệ, sinh `Guid`, tạo `TransferMessage`, serialize JSON bằng `System.Text.Json`, dùng chung một `ticketId` cho JSON và gRPC reply. | `Server/Services/TransferService.cs`, `Server/Models/TransferMessage.cs`, `Server/Services/RabbitMqPublisher.cs` | Đạt |
| **6** | Kết nối RabbitMQ `localhost:5672` (`guest/guest`), khai báo queue durable `library.transfers`, gửi JSON qua default exchange `""` với routing key `library.transfers`, đợi hoàn tất gửi rồi mới trả response; quản lý connection/channel bằng `RabbitMQ.Client` 7.1.2 tránh rò rỉ tài nguyên. | `Server/Services/RabbitMqPublisher.cs`, `Server/Services/RabbitMqOptions.cs` | Đạt |
| **7** | Worker chạy độc lập, khởi động trước Server vẫn kết nối `localhost:5672`, tự khai báo queue `library.transfers`, đăng ký consumer và lắng nghe liên tục. | `Worker/Program.cs`, `Worker/WorkerService.cs`, `Worker/RabbitMqOptions.cs` | Đạt |
| **8** | Worker đọc body, giải mã UTF-8, deserialize JSON lấy `ticketId`, `bookId`, `quantity` và in một dòng `[TRANSFER] TicketId: ..., BookId: ..., Quantity: ...`, xử lý nhiều thông điệp liên tiếp. | `Worker/WorkerService.cs`, `Worker/Models/TransferMessage.cs` | Đạt |
| **9** | Client đặt deadline 3 giây cho `TransferBooksAsync`; bắt `RpcException` phân biệt rõ `DeadlineExceeded`, `InvalidArgument` và các lỗi gRPC khác; không crash. | `Client/Program.cs` | Đạt |
| **10** | Worker tắt auto-ack (`autoAck: false`), cấu hình `prefetchCount: 1`, chỉ `BasicAckAsync` sau khi ghi Console xong; bắt `JsonException` và gọi `BasicNackAsync` với `requeue: false` để tiếp tục nhận thông điệp kế tiếp. | `Worker/WorkerService.cs` | Đạt |
