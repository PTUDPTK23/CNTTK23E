# Bài 5 — Giao tiếp giữa các dịch vụ với gRPC

## Thông tin sinh viên

| Nội dung | Thông tin |
|---|---|
| Họ và tên | Đàm Văn Việt |
| MSSV | dtc245200682 |
| Email | dtc245200682@ictu.edu.vn |
| GitHub | Viet0810 |
| Môn học | Phát triển ứng dụng phân tán |
| Giảng viên | TS. Dương Thu Mây |
| Ngày cập nhật | 09/12/2026 |

Tài liệu: `Bai5_gRPC_Bai-giang.pdf`, phần CalcGrpc trang 30–46 và tiêu chí nộp bài trang 63.

**Phạm vi hiện tại:** đã thực hiện CalcGrpc bước 1–8, gồm bốn phép tính unary, xử lý lỗi, deadline, hủy yêu cầu và server streaming. README ghi kết quả đã chạy của phần này; toàn bộ Bài 5 còn các yêu cầu EduSubmit và hồ sơ nộp bài ở cuối tài liệu.

## 1. Mục tiêu và cấu trúc

Thực hành viết hợp đồng `.proto`, sinh mã hai phía và gọi thủ tục từ xa bằng HTTP/2 + Protocol Buffers.

```text
Bai5/
├── README.md
├── Bai5_gRPC_Bai-giang.pdf
└── CalcGrpc/
    ├── CalcGrpc.slnx
    ├── .gitignore
    ├── evidence/
    │   ├── build.txt
    │   └── client.txt
    └── src/
        ├── CalcGrpcService/
        │   ├── Protos/calculator.proto
        │   ├── Services/CalculatorService.cs
        │   ├── Program.cs
        │   └── appsettings.json
        └── CalcGrpcClient/
            └── Program.cs
```

`CalcGrpcService` phục vụ gRPC ở `http://localhost:5200`. `CalcGrpcClient` là ứng dụng console gọi dịch vụ. Hai project cùng dùng một file `calculator.proto` đặt trong project máy chủ; không sửa mã sinh trong `obj/`.

## 2. Điều kiện và cách chạy

- .NET SDK 10; môi trường kiểm chứng dùng SDK `10.0.403`.
- PowerShell hoặc terminal tương đương.
- Internet khi khôi phục các gói NuGet lần đầu.
- Cổng 5200 còn trống để khởi động máy chủ.

Các gói đang dùng:

| Project | Gói | Phiên bản |
|---|---|---|
| Máy chủ | Grpc.AspNetCore | 2.85.0 |
| Máy khách | Google.Protobuf | 3.36.2 |
| Máy khách | Grpc.Net.Client | 2.85.0 |
| Máy khách | Grpc.Tools | 2.86.0 |

Từ thư mục `Bai5`, khôi phục và build:

```powershell
cd CalcGrpc
dotnet restore CalcGrpc.slnx
dotnet build CalcGrpc.slnx
```

Terminal 1, tại thư mục `CalcGrpc`, chạy máy chủ và giữ terminal hoạt động:

```powershell
dotnet run --project src/CalcGrpcService --urls http://localhost:5200
```

Kết quả khởi động cần thấy: `Now listening on: http://localhost:5200`.

Terminal 2, cũng tại thư mục `CalcGrpc`, chạy máy khách:

```powershell
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

Máy khách mặc định dùng địa chỉ trên nếu không truyền đối số. Nhấn `Ctrl+C` ở terminal máy chủ để dừng; khởi động lại sau khi thay đổi mã máy chủ.

## 3. Hợp đồng và luồng giao tiếp

Hợp đồng có `package calc`, namespace C# `CalcGrpc`, service `Calculator`.

| RPC | Đầu vào | Đầu ra | Kiểu gọi |
|---|---|---|---|
| Add | CalcRequest | CalcReply | Unary |
| Subtract | CalcRequest | CalcReply | Unary |
| Multiply | CalcRequest | CalcReply | Unary |
| Divide | CalcRequest | CalcReply | Unary |
| MultiplicationTable | TableRequest | stream TableRow | Server streaming |

Các trường: `CalcRequest` có `double a = 1`, `double b = 2`; `CalcReply` có `double result = 1`; `TableRequest` có `int32 number = 1`, `int32 delay_ms = 2`; `TableRow` có `int32 step = 1`, `string line = 2`.

Luồng unary:

```text
Console → CalculatorClient → đóng gói Protobuf → HTTP/2
        → server stub → CalculatorService → CalcReply
        → Protobuf qua HTTP/2 → client stub → hiển thị kết quả
```

Với streaming, client gửi một `TableRequest`; server gửi lần lượt 10 `TableRow`. Client đọc bằng `await foreach` trên `ResponseStream.ReadAllAsync()`. Server ghi bằng `responseStream.WriteAsync()` và truyền `context.CancellationToken` vào `Task.Delay` để dừng khi cuộc gọi hết hạn hoặc bị hủy.

Máy chủ dùng `AddGrpc()` và `MapGrpcService<CalculatorService>()`. Cấu hình Kestrel `Protocols: Http2` phục vụ HTTP/2 không TLS trong môi trường thực hành. Việc mở URL bằng trình duyệt HTTP/1.1 không thay thế kiểm thử gRPC.

## 4. Kết quả kiểm thử thực tế

Ngày 09/12/2026, chạy lại build và client với máy chủ đang hoạt động tại cổng 5200. Log được lưu tại [build.txt](CalcGrpc/evidence/build.txt) và [client.txt](CalcGrpc/evidence/client.txt).

| Ca | Dữ liệu/thao tác | Mong đợi | Kết quả thực tế |
|---|---|---|---|
| Build | `dotnet build CalcGrpc.slnx` | Thành công | 0 lỗi, 0 cảnh báo |
| Cộng | Add(10, 20) | 30 | 30 |
| Trừ | Subtract(10, 3) | 7 | 7 |
| Nhân | Multiply(7, 8) | 56 | 56 |
| Chia | Divide(100, 4) | 25 | 25 |
| Chia cho 0 | Divide(10, 0) | InvalidArgument | InvalidArgument, `Khong the chia cho 0.` |
| Deadline | Add, deadline ở quá khứ | DeadlineExceeded | DeadlineExceeded |
| Hủy | Hủy token trước khi gọi Add | Cancelled | Cancelled |
| Streaming đầy đủ | Number=7, DelayMs=200 | 10 dòng, từ 7 đến 70 | Nhận đủ 10 dòng |
| Streaming hết hạn | Number=9, DelayMs=200, deadline 700 ms | Luồng bị ngắt, DeadlineExceeded | Nhận 4 dòng (9, 18, 27, 36), sau đó DeadlineExceeded |

Số dòng trước deadline phụ thuộc thời gian lập lịch và độ trễ; 4 dòng là kết quả lần chạy được lưu, không phải cam kết cho mọi lần chạy.

Trích kết quả:

```text
Add(10, 20) = 30
Subtract(10, 3) = 7
Multiply(7, 8) = 56
Divide(100, 4) = 25
Chia cho 0: InvalidArgument - Khong the chia cho 0.
Qua han: DeadlineExceeded
Da huy: Cancelled
...
Nhan dong 10: 7 x 10 = 70
...
Loi RPC: DeadlineExceeded sau 4 dong
```

Ảnh hai terminal do sinh viên cung cấp trong hội thoại cho thấy máy chủ nghe cổng 5200, log gửi từng dòng và client nhận đủ bảng 7, bảng 9 hết hạn sau 4 dòng. **Ảnh chưa được lưu thành file trong thư mục bài.** Cần lưu ảnh vào `CalcGrpc/evidence/` và bổ sung liên kết trước khi nộp; log văn bản hiện đã có trong repository làm việc.

## 5. Phá thử và giới hạn kiểm chứng

Các ca lỗi sau đã chạy lại, kết quả đối chiếu trong `client.txt`. Cột mong đợi dưới đây tổng hợp từ yêu cầu tài liệu; không phải bằng chứng rằng đã ghi dự đoán trước lần chạy ban đầu.

| Thao tác | Mong đợi theo tài liệu | Kết quả thật | Giải thích |
|---|---|---|---|
| Chia cho 0 | InvalidArgument | InvalidArgument | Máy chủ chủ động ném RpcException cho đầu vào không hợp lệ |
| Đặt deadline trong quá khứ | DeadlineExceeded | DeadlineExceeded | Hạn đã hết nên không thể tiếp tục chờ kết quả |
| Hủy token trước khi gọi | Cancelled | Cancelled | Bên gọi chủ động hủy yêu cầu |
| Đặt deadline 700 ms cho luồng cách nhau 200 ms | Luồng bị ngắt giữa chừng | 4 dòng rồi DeadlineExceeded | Dữ liệu đã nhận vẫn có thể dùng; deadline kết thúc phần còn lại |

Các kiểm tra `Number` ngoài 1–9 và `DelayMs` âm đã có trong mã máy chủ nhưng chưa có ca gọi tương ứng trong client. Chưa thực hiện các thí nghiệm đổi field number, bỏ Http2 hoặc tắt máy chủ trong lần kiểm chứng này. Để đáp ứng đúng yêu cầu trang 41, cần ghi dự đoán trước khi thực hiện các thí nghiệm bổ sung.

## 6. Giải thích thiết kế gRPC

### Năm câu hỏi thiết kế áp dụng cho CalcGrpc

1. **Ranh giới:** console gọi dịch vụ tính toán qua mạng và cần chờ kết quả. Bài minh họa giao tiếp bằng gRPC giữa các tiến trình.
2. **Thủ tục:** Add, Subtract, Multiply, Divide dùng unary vì mỗi yêu cầu có một kết quả; MultiplicationTable dùng server streaming để trả từng dòng theo thời gian.
3. **Thông điệp:** bốn phép tính dùng chung CalcRequest/CalcReply. Streaming dùng TableRequest/TableRow. Mỗi trường có kiểu và số thứ tự cố định theo hợp đồng ở mục 3.
4. **Lỗi và thời gian:** chia cho 0 hoặc dữ liệu bảng sai dùng InvalidArgument. Client minh họa DeadlineExceeded và Cancelled; server dùng token để ngừng công việc. Các lời gọi unary thông thường hiện chưa đặt deadline; đây là điểm cần cải thiện khi áp dụng vào dịch vụ thực tế.
5. **Kết nối:** client tạo GrpcChannel tới localhost:5200, dùng lại kênh cho các lời gọi trong cùng lần chạy. Hợp đồng do project máy chủ giữ, client tham chiếu trực tiếp khi build.

### Vì sao khai báo Server và Client khác nhau?

`GrpcServices="Server"` sinh lớp `Calculator.CalculatorBase` để máy chủ kế thừa. `GrpcServices="Client"` sinh `Calculator.CalculatorClient` để bên gọi sử dụng. Grpc.Tools chạy khi build; mã sinh nằm trong `obj/`, không sửa hoặc đưa các file sinh này lên Git.

### Client stub và server stub làm gì?

Client stub chuyển đối tượng thành Protobuf, gửi cuộc gọi và mở gói phản hồi. Server stub nhận cuộc gọi, mở gói yêu cầu, chuyển đến phương thức hiện thực và đóng gói kết quả. Stub giúp lời gọi trông giống gọi hàm, nhưng vẫn có rủi ro mạng, máy chủ không hoạt động, hết hạn và hủy.

### Vì sao không đổi số thứ tự trường?

Protobuf nhận diện trường bằng số thứ tự trên dây. Đổi tên nhưng giữ số và kiểu tương thích có thể giữ khả năng đọc dữ liệu; đổi số có thể làm hai phía hiểu sai dữ liệu dù build riêng vẫn thành công. Khi mở rộng nên thêm trường bằng số mới, không tái sử dụng số của trường đã bỏ.

### JSON và Protobuf khác nhau thế nào?

JSON là văn bản, mang tên trường và dễ đọc bằng mắt. Protobuf là nhị phân, sử dụng số trường và mã sinh để đóng/mở gói. Kích thước phụ thuộc dữ liệu; không suy ra tốc độ chỉ từ số byte.

| Phép so sánh | JSON | Protobuf | Nguồn |
|---|---:|---:|---|
| Một yêu cầu chấm bài EduSubmit trong ví dụ | 134 byte | 79 byte, gồm 5 byte khung gRPC | PDF trang 58, số liệu tham khảo |
| Đo thực tế trong bài của sinh viên | Chưa đo | Chưa đo | Chưa triển khai client đo EduSubmit |

Số liệu tài liệu tương ứng Protobuf bằng khoảng 59% JSON, giảm khoảng 41% phần dữ liệu được so sánh. Đây không phải kết quả benchmark của CalcGrpc hay của sinh viên. Cần thực hiện phép đo riêng cho phần EduSubmit trước khi hoàn tất tiêu chí này.

### API bên ngoài và API nội bộ

Trong thiết kế EduSubmit của bài giảng, REST/JSON tại Submission.GrpcApi cổng 5000 phục vụ bên ngoài; API này gọi Grading.GrpcService cổng 5101 bằng gRPC/Protobuf rồi chuyển kết quả về JSON. gRPC phù hợp cho lời gọi giữa dịch vụ có hợp đồng chặt chẽ; trình duyệt cần lớp API phù hợp hoặc giải pháp như gRPC-Web. Phần EduSubmit này chưa có mã trong thư mục hiện tại.

## 7. Nhật ký thực hành

Các bước dưới đây ghi lại công việc đã thực hiện trong buổi hướng dẫn ngày 09/12/2026; không thay thế lịch sử commit.

| Bước | Công việc | Trạng thái |
|---|---|---|
| 1 | Tạo solution, hai project, cài NuGet, .gitignore | Đã có; build đạt |
| 2 | Viết calculator.proto: 5 RPC, 4 message | Đã có |
| 3 | Khai báo Protobuf Server/Client, sinh mã | Build đạt |
| 4 | Hiện thực bốn phép tính và lỗi chia cho 0 | Đã chạy kiểm chứng |
| 5 | Đăng ký gRPC, cấu hình Http2, chạy cổng 5200 | Máy chủ hoạt động |
| 6 | Console gọi bốn phép tính | Kết quả đúng |
| 7 | Bắt lỗi, kiểm tra deadline và hủy | Đúng ba mã trạng thái |
| 8 | Server streaming và deadline giữa luồng | 10 dòng bảng 7; bảng 9 dừng sau 4 dòng trong lần chạy lưu log |
| Hồ sơ | Viết README và lưu log build/client | Đã thực hiện |

## 8. Đối chiếu yêu cầu toàn bộ Bài 5

| Tiêu chí trang 63 | Điểm | Đã có | Phần còn thiếu |
|---|---:|---|---|
| Chạy được | 4 | CalcGrpc build sạch, bốn phép tính, streaming, lỗi/deadline/hủy | EduSubmit gồm REST :5000, gRPC :5101, client trực tiếp và BT1 GetSubmissionHistory |
| requests.http | 2 | Console kiểm thử phần gRPC CalcGrpc | requests.http ≥6 ca REST cho EduSubmit; REST Client không dùng thay console để gọi gRPC thuần |
| Giải thích | 2 | Năm câu thiết kế CalcGrpc, Server/Client, phân biệt giao thức | Thiết kế EduSubmit theo triển khai thực tế; bảng đo JSON/Protobuf của sinh viên |
| Phá thử | 1 | Bốn ca lỗi có log thực tế | Bổ sung bảng dự đoán ghi trước khi thử theo trang 41 và lưu minh chứng |
| Git & PR | 1 | Có .gitignore trong CalcGrpc | Chưa có bằng chứng ≥8 commit hoặc PR; chỉ sửa thư mục sinh viên khi đưa vào repo lớp |

Bài luyện tập trang 45 yêu cầu **Sqrt bắt buộc**: hiện chưa triển khai. Countdown là phần làm thêm nếu kịp. BT1 GetSubmissionHistory của EduSubmit là bắt buộc; BT2–BT4 ở trang 60 là các phần mở rộng.

