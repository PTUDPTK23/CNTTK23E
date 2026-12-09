# Bài 5: Giao tiếp giữa các dịch vụ với gRPC và Protocol Buffers (`CalcGrpc` & `EduSubmit`)

- **Sinh viên thực hiện:** Lường Thị Giang
- **MSSV:** `dtc245200988`
- **Lớp:** `CNTT K23E`
- **Email:** `dtc245200988@ictu.edu.vn`

---

## 1. Hướng dẫn lệnh chạy (Build & Run)

### Phần 1: Ví dụ cơ bản `CalcGrpc`

- **Cửa sổ 1 — Chạy máy chủ gRPC (`CalcGrpcService` - cổng `5200`):**
  ```powershell
  cd CalcGrpc
  dotnet run --project src/CalcGrpcService --urls http://localhost:5200
  ```
- **Cửa sổ 2 — Chạy máy khách (`CalcGrpcClient`):**
  ```powershell
  cd CalcGrpc
  dotnet run --project src/CalcGrpcClient
  ```

### Phần 2: Hệ thống nộp và chấm bài `EduSubmit` (`GrpcSubmissionSystem`)

- **Cửa sổ 1 — Chạy dịch vụ chấm điểm nội bộ (`Grading.GrpcService` - cổng `5101`):**
  ```powershell
  cd GrpcSubmissionSystem
  dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
  ```
- **Cửa sổ 2 — Chạy API biên nhận bài (`Submission.GrpcApi` - cổng `5000`):**
  ```powershell
  cd GrpcSubmissionSystem
  dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
  ```
- **Cửa sổ 3 — Kiểm thử & đo kích thước gói tin:**
  - Chạy client console đo kích thước JSON/Protobuf và kiểm thử BT1 (`GetSubmissionHistory`):
    ```powershell
    cd GrpcSubmissionSystem
    dotnet run --project src/Submission.GrpcClient
    ```
  - Hoặc chạy các ca kiểm thử REST trong file `requests.http` gửi tới `http://localhost:5000/api/submissions`.

---

## 2. Trả lời 3 câu hỏi đặt vấn đề của Bài 5

1. **Câu 1: Hàm chấm bài `Grade(bai)` chuyển sang một máy khác. Có cách nào để chỗ gọi vẫn chỉ viết một dòng "gọi hàm" như cũ không?**
   - **Trả lời:** **Có**, thông qua cơ chế **RPC (gRPC)** với dòng lệnh: `var reply = await gradingClient.GradeSubmissionAsync(req);`. Lớp **Client Stub** (`GradingServiceClient`) sinh tự động từ tệp `.proto` sẽ đảm nhận toàn bộ việc đóng gói dữ liệu thành nhị phân Protobuf, gửi qua HTTP/2 và mở gói kết quả. Tuy nhiên, khác với gọi hàm cục bộ, khi gọi qua mạng bắt buộc phải xử lý ngoại lệ `RpcException` và đặt `deadline` để tránh treo ứng dụng khi dịch vụ nội bộ gặp sự cố.

2. **Câu 2: Vì sao trình duyệt của sinh viên KHÔNG gọi thẳng dịch vụ chấm bài (`Grading.GrpcService`), mà phải đi qua API nộp bài (`Submission.GrpcApi`)?**
   - **Trả lời:** Có 2 lý do chính:
     - **Khác biệt giao thức:** Dịch vụ chấm gRPC chỉ giao tiếp qua **HTTP/2 + Protobuf nhị phân** (trình duyệt web thông thường mở trực tiếp sẽ bị từ chối với lỗi `400 HTTP/2 only`).
     - **Phân tách ranh giới bảo mật:** Dịch vụ chấm điểm là API nội bộ nằm sau tường lửa, không phơi bày trực tiếp ra ngoài. `Submission.GrpcApi` đóng vai trò **API biên (Gateway)** tiếp nhận chuẩn REST/JSON quen thuộc từ trình duyệt, kiểm tra dữ liệu đầu vào rồi mới chuyển tiếp lời gọi gRPC vào bên trong.

3. **Câu 3: Cùng một bài nộp, gửi bằng JSON (REST) và bằng Protobuf (gRPC): bên nào nhỏ hơn, nhỏ hơn khoảng bao nhiêu phần trăm?**
   - **Trả lời:** **Protobuf nhỏ hơn JSON**. Cụ thể với một bài nộp tiêu chuẩn trong bài thực hành:
     - **Xét phần nội dung (Payload):** Yêu cầu Protobuf tốn **79 byte** (74B dữ liệu + 5B khung gRPC) so với **134 byte** của JSON — tức Protobuf chỉ bằng **~59%** (nhỏ hơn **~41%**). Tính cả yêu cầu và phản hồi là **163 byte** so với **261 byte** (bằng **~62%**).
     - **Tính cả HTTP/2 header qua 100 lần gọi thực tế:** Tổng lưu lượng gRPC là **43.500 byte** so với **53.584 byte** của REST — Protobuf bằng **~81%** (tiết kiệm **~19%**).

---

## 3. Giải thích thiết kế gRPC của `EduSubmit` (5 câu hỏi thiết kế)

1. **Ranh giới dịch vụ:** `Submission.GrpcApi` (cổng `5000`) là API biên nhận REST/JSON từ bên ngoài và gọi nội bộ sang `Grading.GrpcService` (cổng `5101`) bằng gRPC. Vì sinh viên cần nhận điểm ngay sau khi nộp bài nên dùng lời gọi RPC đồng bộ (`unary`).
2. **Thủ tục (RPC):** Sử dụng `GradeSubmission` (`unary`) để chấm điểm từng bài nộp; mở rộng thêm `GetSubmissionHistory` (`unary` - BT1) để truy vấn lịch sử bài nộp đã chấm của một sinh viên.
3. **Thông điệp (Message):** Đầu vào `GradeSubmissionRequest` gồm `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`. Đầu ra `GradeSubmissionReply` gồm `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
4. **Lỗi và thời gian (Deadline & Fault Tolerance):** Đặt `deadline` **3 giây** cho mỗi lời gọi gRPC. Khi dịch vụ chấm bị tắt hoặc quá hạn, `Submission.GrpcApi` bắt `RpcException` và trả về mã lỗi chuẩn **HTTP 503 (Service Unavailable)** cho máy khách thay vì lỗi 500.
5. **Kết nối & Cấu hình:** Địa chỉ dịch vụ chấm (`http://localhost:5101`) được cấu hình trong `appsettings.json` (`GradingUrl`), đăng ký `GrpcChannel` và `GradingServiceClient` dạng `AddSingleton` vào DI để tái sử dụng kết nối HTTP/2.

---

## 4. Vì sao phân tách Server/Client và API ngoài/trong?

- **Phân tách Server / Client từ cùng một tệp `.proto`:**
  - Tệp hợp đồng `.proto` (`calculator.proto`, `grading.proto`) là nguồn sự thật duy nhất. Khi biên dịch (`dotnet build`), công cụ `Grpc.Tools` sinh mã khác nhau tùy theo vai trò:
    - Phía máy chủ (`GrpcServices="Server"`): sinh lớp cơ sở (`CalculatorBase`, `GradingServiceBase`) để lập trình viên kế thừa (`override`) và cài đặt nghiệp vụ.
    - Phía máy khách (`GrpcServices="Client"`): sinh lớp đại diện (`CalculatorClient`, `GradingServiceClient`) để gọi thủ tục từ xa như gọi hàm cục bộ, đảm bảo hai bên luôn khớp kiểu dữ liệu ngay lúc biên dịch.
- **Phân tách API ngoài (REST/JSON) và API trong (gRPC/Protobuf):**
  - **API hướng máy khách (cửa trước):** Sử dụng REST/JSON trên HTTP/1.1 hoặc HTTP/2 để trình duyệt, ứng dụng di động và công cụ kiểm thử dễ dàng giao tiếp, đọc hiểu dữ liệu văn bản và tương thích ngược.
  - **API nội bộ (cửa sau):** Sử dụng gRPC (HTTP/2 + Protobuf nhị phân) giữa `Submission.GrpcApi` và `Grading.GrpcService` để giảm kích thước gói tin, giảm độ trễ và ép kiểu dữ liệu chặt chẽ bằng hợp đồng `.proto`.

---

## 5. Bảng số đo kích thước JSON vs Protobuf và giải thích

| Thành phần đo                | REST / JSON  | gRPC / Protobuf (kèm 5B khung) | Tỷ lệ Protobuf / JSON  |
| :--------------------------- | :----------: | :----------------------------: | :--------------------: |
| Nội dung Yêu cầu (`Request`) |   134 byte   |            79 byte             |   ~59% (nhỏ hơn 41%)   |
| Nội dung Phản hồi (`Reply`)  |   127 byte   |            84 byte             |   ~66% (nhỏ hơn 34%)   |
| **Tổng cộng 1 lượt gọi**     | **261 byte** |          **163 byte**          | **~62% (nhỏ hơn 38%)** |

- **Giải thích:** JSON truyền dữ liệu dưới dạng chuỗi văn bản và phải lặp lại đầy đủ tên các trường (`"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`) trong mỗi gói tin. Ngược lại, Protocol Buffers mã hóa dữ liệu sang dạng nhị phân và **không gửi tên trường trên đường truyền**, mà chỉ gửi mã định danh số thứ tự trường (`1, 2, 3, 4`) cùng giá trị đã nén, giúp giảm ~38%–41% kích thước nội dung gói tin.

---

## 6. Bảng kiểm thử Phá thử (Fault Injection) cho cả `CalcGrpc` & `EduSubmit`

| STT |  Hệ thống   | Thao tác phá thử                                                    | Dự đoán trước khi chạy       | Kết quả thật                                   | Giải thích nguyên nhân                                                                             |
| :-: | :---------: | :------------------------------------------------------------------ | :--------------------------- | :--------------------------------------------- | :------------------------------------------------------------------------------------------------- |
|  1  | `CalcGrpc`  | Gọi `Divide(10, 0)` hoặc `MultiplicationTable` với `Number = 10`    | Báo lỗi tham số không hợp lệ | `RpcException: InvalidArgument`                | Máy chủ chủ động kiểm tra điều kiện và ném `StatusCode.InvalidArgument`.                           |
|  2  | `CalcGrpc`  | Đặt `deadline` 700ms cho luồng bảng cửu chương (mỗi dòng 200ms)     | Nhận 3–4 dòng rồi ngắt       | Nhận 4 dòng đầu, sau đó báo `DeadlineExceeded` | Hết hạn chót, gRPC tự ngắt luồng và lan truyền hủy về máy chủ.                                     |
|  3  | `EduSubmit` | Tắt `Grading.GrpcService` (cổng `5101`) rồi gửi bài qua cổng `5000` | API trả lỗi 503              | `503 Service Unavailable` (`gRPC Unavailable`) | Dịch vụ nội bộ ngừng hoạt động, API biên bắt `RpcException` và trả lỗi 503 rõ ràng.                |
|  4  | `EduSubmit` | Đổi `GradingUrl` trong `appsettings.json` sang cổng sai `5999`      | API trả lỗi 503              | `503 Service Unavailable`                      | Sai địa chỉ dịch vụ nội bộ, không thiết lập được kênh kết nối HTTP/2.                              |
|  5  | `EduSubmit` | Gửi JSON thiếu trường `answerText` (trước khi sửa code)             | Lỗi 500                      | `500 ArgumentNullException`                    | Chuỗi trong Protobuf không chấp nhận giá trị `null`. Đã khắc phục bằng `request.AnswerText ?? ""`. |
|  6  |   Cả hai    | Mở trực tiếp cổng gRPC (`5200` / `5101`) bằng trình duyệt web       | Trình duyệt bị từ chối       | Lỗi `400 Bad Request` (`HTTP/2 only`)          | Dịch vụ gRPC chỉ cấu hình giao thức HTTP/2 nhị phân, không phục vụ HTTP/1.1 của trình duyệt.       |
|  7  |   Cả hai    | Xóa cấu hình `"Protocols": "Http2"` trong Kestrel của máy chủ gRPC  | Lỗi giao thức                | Báo lỗi `HTTP_1_1_REQUIRED` (API trả 503)      | Chạy không TLS (`http://`) bắt buộc phải ép Kestrel dùng HTTP/2.                                   |

---

## 7. Ảnh minh chứng kết quả (thư mục `image/`)

### A. Phần 1: Thực hành `CalcGrpc`

- **Bước 1 (`Bước 1.png`):**
  <img src="image/Bước 1.png" alt="Buoc 1" />
- **Bước 2 (`Bước 2.png`):**
  <img src="image/Bước 2.png" alt="Buoc 2" />
- **Bước 3 (`Bước 3.png`):**
  <img src="image/Bước 3.png" alt="Buoc 3" />
- **Bước 4 (`Bước 4.png`):**
  <img src="image/Bước 4.png" alt="Buoc 4" />
- **Bước 5 (`Bước 5.png`):**
  <img src="image/Bước 5.png" alt="Buoc 5" />
- **Bước 6 (`Bước 6.png`):**
  <img src="image/Bước 6.png" alt="Buoc 6" />
- **Bước 7 (`Bước 7.png`):**
  <img src="image/Bước 7.png" alt="Buoc 7" />
- **Bước 8 (`Bước 8.png`, `Bước 8.1.png`):**
  <img src="image/Bước 8.png" alt="Buoc 8" />
  <img src="image/Bước 8.1.png" alt="Buoc 8.1" />

### B. Phần 2: Hệ thống `EduSubmit` gRPC (`GrpcSubmissionSystem`)

- **Bước E1 (`Edu-Buoc1.png`):**
  <img src="image/Edu-Buoc1.png" alt="Edu-Buoc1" />
- **Bước E2 (`Edu-Buoc2.png`):**
  <img src="image/Edu-Buoc2.png" alt="Edu-Buoc2" />
- **Bước E3 (`Edu-Buoc3.png`):**
  <img src="image/Edu-Buoc3.png" alt="Edu-Buoc3" />
- **Bước E4 (`Edu-Buoc4.png`):**
  <img src="image/Edu-Buoc4.png" alt="Edu-Buoc4" />
- **Bước E5 (`Edu-Buoc5.png`):**
  <img src="image/Edu-Buoc5.png" alt="Edu-Buoc5" />
- **Bước E6 (`Edu-Buoc6.png`):**
  <img src="image/Edu-Buoc6.png" alt="Edu-Buoc6" />
- **Bước E7 (`Edu-Buoc7.png`):**
  <img src="image/Edu-Buoc7.png" alt="Edu-Buoc7" />
- **Bước E8 (`Edu-Buoc8.png`):**
  <img src="image/Edu-Buoc8.png" alt="Edu-Buoc8" />
