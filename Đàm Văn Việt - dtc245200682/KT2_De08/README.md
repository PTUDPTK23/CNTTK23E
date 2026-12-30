# Bài kiểm tra số 2

## Đề 08 — Cấp vật tư cho xưởng (yêu cầu 1–10)

Sinh viên: Đàm Văn Việt — dtc245200682.

Luồng: console Client gọi unary gRPC IssueMaterials qua HTTP/2 tại localhost:5000.
Server kiểm tra dữ liệu, tạo Guid, gửi JSON qua RabbitMQ default exchange với
routing key workshop.materials rồi trả cùng mã phiếu. Worker tự khai báo queue,
nhận JSON và in IssueId, ItemCode, Quantity. Queue durable; worker tắt auto-ack,
chỉ ack sau khi in phiếu; JSON sai bị reject với requeue=false.
Client đặt deadline 3 giây và phân biệt DeadlineExceeded với InvalidArgument.

### Chạy

Cần .NET 10 và RabbitMQ localhost:5673 (tài khoản mặc định guest/guest).
Nếu dùng Docker Desktop, mở ứng dụng và chờ engine chạy rồi tạo RabbitMQ:

```powershell
docker run -d --name rabbitmq-de08 -p 127.0.0.1:5673:5672 -p 127.0.0.1:15673:15672 rabbitmq:4-management-alpine
```

Nếu container đã tồn tại thì dùng `docker start rabbitmq-de08`.

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx
```

Trong ba terminal tại thư mục solution, lần lượt chạy:

```powershell
dotnet run --project Worker --no-build
dotnet run --project Server --no-build
dotnet run --project Client --no-build -- VT01 5
```

Mỗi lệnh chạy ở một terminal riêng. Worker phải chạy được trước Server.
Client nhận mã phiếu và Worker in cùng mã đó, mặt hàng VT01, số lượng 5.

### Kiểm thử và đối chiếu

| Mục | Cài đặt / kiểm tra |
|---|---|
| 1 | Protos/materials.proto, unary IssueMaterials, đủ trường |
| 2 | Server.csproj sinh base; MaterialGrpcService kế thừa; AddGrpc và MapGrpcService |
| 3 | Client.csproj sinh stub; Client nhận hai đối số và in IssueId |
| 4 | Kiểm tra chuỗi rỗng/trắng, số lượng < 1 trước khi gửi |
| 5 | Guid mới; cùng IssueId trong JSON và reply |
| 6 | Queue workshop.materials; exchange rỗng; await gửi trước return |
| 7 | Worker tự khai báo queue trước đăng ký consumer |
| 8 | Consumer giải mã JSON và in ba trường trên một dòng |
| 9 | Deadline 3 giây; thông báo riêng cho DeadlineExceeded và InvalidArgument |
| 10 | autoAck=false; ack sau khi in; bắt JsonException và reject requeue=false |

Ca hợp lệ: `VT01 5`, `VT02 12`; mong đợi hai mã khác nhau và Worker in đúng dữ liệu.
Ca lỗi: `VT01 0`, `VT01 -2`, `"   " 5`, `"" 5`; mong đợi InvalidArgument,
không gửi phiếu. Tham số thiếu hoặc số không nguyên: Client in hướng dẫn sử dụng.
RabbitMQ không kết nối được: Client báo Unavailable, không trả mã thành công.

Nhật ký 30/12/2026: hoàn thiện và đối chiếu đủ yêu cầu 1–8. Build thành công
0 warning, 0 error. RabbitMQ riêng rabbitmq-de08 chạy tại localhost:5673;
giao diện quản trị http://localhost:15673 (guest/guest). Worker sẵn sàng trước
Server. Hai phiếu VT01/5, VT02/12 thành công, có mã khác nhau và khớp mã Worker
in cùng dữ liệu. Bốn ca sai đều nhận InvalidArgument, Worker chỉ nhận đúng hai
phiếu hợp lệ. Queue durable để tương thích RabbitMQ đang chạy; chưa bật
persistent cho thông điệp. Sau kiểm thử đã dừng Server/Worker, giữ RabbitMQ chạy.
Bằng chứng nằm trong evidence/client.log, evidence/server.log, evidence/worker.log.
Bản nộp nằm trong `Đàm Văn Việt - dtc245200682/KT2_De08/`.
Nhánh nộp: `kt2-de08-dtc245200682`.
Tiêu đề commit và Pull Request: `KT2 - De08 - dtc245200682 - Đàm Văn Việt`.

### Kiểm thử nâng cao

Đã chạy thực tế: dữ liệu sai hiện thông báo riêng; JSON sai bị từ chối,
worker tiếp tục nhận VT03/7; queue Ready=0, Unacked=0 sau xử lý.
Thử server chậm 5 giây: client hết hạn sau khoảng 3,20 giây, hiển thị đúng
thông báo hết thời gian. Đã gỡ độ trễ thử nghiệm và build lại 0 lỗi, 0 cảnh báo.
Bằng chứng: evidence/advanced-results.log và evidence/advanced-worker.log.

Có thể chạy lại toàn bộ kiểm thử nâng cao bằng `python verify-advanced.py`.
Cần Python 3 và RabbitMQ riêng đang chạy. Dừng Server và Worker trước khi chạy
script; script tự khởi động/dừng chúng, tạm thêm độ trễ để thử deadline rồi
khôi phục mã nguồn và build lại. Không sửa mã thủ công trong lúc script chạy.

### Cấu trúc bản nộp

`Test02Starter.slnx` chứa ba project `Client`, `Server`, `Worker`; hợp đồng dùng
chung ở `Protos/materials.proto`. `NuGet.Config` của bản nộp dùng nuget.org,
cần Internet khi restore lần đầu. Không nộp bin/, obj/, .vs/ hoặc gói starter zip.
RabbitMQ dùng container riêng để tách hàng đợi khỏi các bài thực hành khác.
