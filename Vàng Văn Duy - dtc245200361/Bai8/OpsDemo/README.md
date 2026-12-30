# Bài 8 – Phần 2: OpsDemo

Phần này có hai dịch vụ .NET 10: `WebApi` nhận yêu cầu ở cổng 5000 và gọi `BackendWorker` ở cổng 5100. `BackendWorker` có công tắc lỗi để quan sát retry, timeout, mất phản hồi và Idempotency-Key.

## MSSV

MSSV dùng trong mã là `DTC245200361`, theo bài đã có trong workspace. Job đầu tiên là `36101`.

## Chạy bằng dotnet

Mở hai terminal tại thư mục `OpsDemo`:

```powershell
dotnet run --project src/BackendWorker
```

```powershell
dotnet run --project src/WebApi
```

Gửi các ca trong `requests.http` bằng REST Client. Ca 1–10 kiểm tra health, cấu hình, timeout và retry. Ca 12–17 là thí nghiệm mất phản hồi và lũy đẳng. Ghi dự đoán của PT1a/PT1b trước khi gửi và ghi kết quả thật sau khi quan sát.

## Chạy bằng Docker Compose

Tạo `.env` từ `.env.example`, bảo đảm MSSV trùng với `src/Shared/StudentInfo.cs`, sau đó:

```powershell
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
```

Trong Compose, `WebApi` gọi `http://backendworker:8080`; `localhost` bên trong container là chính container đó. Kiểm tra xong thì dừng:

```powershell
docker compose down
```

## Kỹ thuật được triển khai

- Cấu hình có thứ tự ưu tiên: appsettings, biến môi trường, biến `DEMO_`, rồi đối số dòng lệnh.
- `/health` kiểm tra tiến trình WebApi; `/health/ready` kiểm tra thêm BackendWorker bằng client không retry.
- Hai Dockerfile build nhiều giai đoạn và Compose chờ BackendWorker healthy trước khi chạy WebApi.
- HttpClient có timeout từng lần 2 giây và tối đa 3 lần retry với exponential backoff cùng jitter.
- `BackendWorker` có log cấu trúc, công tắc `fail`, `slow`, `lose-reply`, bộ nhớ task và worker nền xử lý task mỗi 5 giây.
- Idempotency-Key được chuyển tiếp tới BackendWorker. Gửi lại cùng key trả kết quả cũ thay vì tạo task thứ hai.
- Khi dừng, worker xử lý nốt task đang chờ; Compose cho tiến trình tối đa 10 giây để kết thúc êm.

## Bằng chứng

Chụp ảnh thật sau khi chạy trên máy có Docker: B1 gồm hai terminal và ca 4; B2 gồm `docker compose ps` và ca 3; B3 gồm ca 6 cùng log retry. Không tạo ảnh mẫu vì chúng phải thể hiện kết quả chạy thực tế trên máy.
