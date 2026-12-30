# Bài kiểm tra số 2 — Mã đề 07: Điều chuyển sách

Hệ thống điều chuyển sách gồm 3 project độc lập dùng chung hợp đồng `Protos/library.proto`:
- `Server/`: Dịch vụ gRPC (`LibraryTransferService.TransferBooks`) trên `http://localhost:5000` (HTTP/2), kiểm tra dữ liệu, sinh mã phiếu và đẩy thông điệp JSON vào hàng đợi `library.transfers` của RabbitMQ.
- `Client/`: Ứng dụng Console gọi gRPC `TransferBooks` với `deadline = 3 giây`, phân biệt lỗi `DeadlineExceeded` và `InvalidArgument`.
- `Worker/`: Dịch vụ chạy độc lập lắng nghe hàng đợi `library.transfers`, giải mã JSON, in 1 dòng ra Console, tắt `autoAck` và từ chối JSON lỗi bằng `requeue = false`.

---

## 1. Kiểm tra môi trường (Windows PowerShell)

```powershell
dotnet --version
```
Yêu cầu `.NET SDK 10.0.x`.

Kiểm tra RabbitMQ đang chạy trên `localhost` (cổng `5672`):
```powershell
netstat -ano | Select-String ":5672"
```
Nếu chưa có RabbitMQ, khởi động bằng Docker (nếu có Docker Desktop):
```powershell
docker run -d --name rabbitmq-kt2 -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
Hoặc bật dịch vụ RabbitMQ Server đã cài trên Windows.

---

## 2. Khôi phục package & Build solution

Mở PowerShell tại thư mục `Test02Starter` (thư mục chứa `Test02Starter.slnx` và `NuGet.Config` trỏ về `./offline-feed`):

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

---

## 3. Hướng dẫn chạy (3 Terminal)

### Terminal 1 – Chạy Worker (có thể khởi động trước Server)
```powershell
dotnet run --project Worker
```
Kết quả mong đợi:
```text
[Worker] Dang lang nghe hang doi 'library.transfers'...
```

### Terminal 2 – Chạy gRPC Server
```powershell
dotnet run --project Server
```
Server lắng nghe gRPC (HTTP/2) tại `http://localhost:5000`.

### Terminal 3 – Chạy Client để điều chuyển sách

**Truyền tham số trực tiếp qua dòng lệnh:**
```powershell
dotnet run --project Client -- BOOK001 5
```
Hoặc chạy không tham số rồi nhập từ bàn phím:
```powershell
dotnet run --project Client
```

**Kết quả mong đợi (TEST 1 – hợp lệ):**
- Tại **Terminal 3 (Client):**
  ```text
  Dieu chuyen thanh cong! Ma phieu: PH-XXXXXXXX
  ```
- Tại **Terminal 1 (Worker):**
  ```text
  [Worker] Nhan phieu: PH-XXXXXXXX | Ma dau sach: BOOK001 | So ban: 5
  ```

---

## 4. Các ca kiểm thử lỗi (Terminal 3)

| Ca test | Lệnh PowerShell | Kết quả mong đợi |
|---|---|---|
| Mã đầu sách rỗng | `dotnet run --project Client -- "" 5` | `Loi du lieu (InvalidArgument): Ma dau sach khong duoc de trong.` |
| Mã đầu sách toàn khoảng trắng | `dotnet run --project Client -- "   " 5` | `Loi du lieu (InvalidArgument): Ma dau sach khong duoc de trong.` |
| Số bản sách = 0 | `dotnet run --project Client -- BOOK001 0` | `Loi du lieu (InvalidArgument): So ban sach phai lon hon hoac bang 1.` |
| Số bản sách âm | `dotnet run --project Client -- BOOK001 -2` | `Loi du lieu (InvalidArgument): So ban sach phai lon hon hoac bang 1.` |

---

## 5. Xử lý lỗi thường gặp

- **`BrokerUnreachableException` / `None of the specified endpoints were reachable`**: RabbitMQ chưa chạy trên `localhost:5672`. Khởi động RabbitMQ rồi chạy lại Worker/Server.
- **`Unavailable` tại Client**: gRPC Server (`dotnet run --project Server`) chưa được khởi động hoặc đang bị chặn cổng `5000`.
- **Lỗi khi `dotnet restore`**: Đảm bảo đang đứng đúng thư mục `Test02Starter` có tệp `NuGet.Config` và thư mục `offline-feed/`.
