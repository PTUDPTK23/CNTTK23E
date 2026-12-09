# Bai 5 - Giao tiep giua cac dich vu voi gRPC

- Sinh vien: Pham Bao Lam | MSSV: dtc245200287 | Lop: CNTTK23E
- Mon hoc: Phat trien ung dung phan tan (Giang vien: TS. Duong Thu May)

## 1. Cau truc thu muc Bai 5
- `CalcGrpc/`: `CalcGrpcService` (cong `5200`, unary + server streaming `MultiplicationTable`) va `CalcGrpcClient`.
- `GrpcSubmissionSystem/`: `Grading.GrpcService` (cong `5101`, `GradeSubmission` + `GetSubmissionHistory`), `Submission.GrpcApi` (cong `5000`, REST `POST /api/submissions` goi gRPC), `Submission.GrpcClient`, va `requests.http`.

## 2. 5 cau hoi thiet ke gRPC cho EduSubmit
1. **Ranh gioi:** `Submission.GrpcApi` (API bien, nhan REST/JSON) goi sang dich vu noi bo `Grading.GrpcService` qua gRPC/Protobuf; can doi diem de tra ngay cho sinh vien nen dung RPC dong bo (`await ...Async`).
2. **Thu tuc:** `GradeSubmission` (unary) cham bai va tra diem/nhan xet; `GetSubmissionHistory` (unary) tra danh sach bai da cham theo `student_id`.
3. **Thong diep:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest`: `student_id = 1`.
   - `GradeRecord`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`.
   - `HistoryReply`: `student_id = 1`, `records = 2`.
4. **Loi va thoi gian:** Dat `deadline` 3 giay cho `GradeSubmissionAsync`; du lieu thieu/sai tra `400` (REST) hoac `RpcException(StatusCode.InvalidArgument)` (gRPC); dich vu cham tat hoac qua han thi API tra `503 Service Unavailable`.
5. **Ket noi:** `Grading.GrpcService` nghe o `http://localhost:5101` (Kestrel `Http2`); `Submission.GrpcApi` doc `GradingUrl` tu `appsettings.json`, dang ky `GrpcChannel` va `GradingServiceClient` dang `Singleton` trong DI; file `Protos/grading.proto` nam tai `Grading.GrpcService` va duoc sinh ma cho ca 2 phia.

## 3. GrpcServices="Server" / "Client", API ngoai / trong va so sanh JSON vs Protobuf
- `GrpcServices="Server"` sinh lop co so `GradingServiceBase` de server ke thua va override thu tuc; `GrpcServices="Client"` sinh `GradingServiceClient` de client goi ham qua channel.
- REST/GraphQL phu hop o bien ngoai (trinh duyet, mobile, de doc/go loi JSON); gRPC phu hop o noi bo giua cac dich vu (HTTP/2 da luong, Protobuf gon, kiem tra kieu luc bien dich, ho tro streaming).

| Muc do | REST / JSON | gRPC / Protobuf | Nhan xet |
| --- | --- | --- | --- |
| Request mau trong Submission.GrpcClient (JSON UTF-8 compact) | 133 byte | 78 byte (message + 5-byte gRPC prefix) | Protobuf nho hon ~41%; payload khac vi du trong slide |
| Response mau | 127 byte | 84 byte (message + 5-byte gRPC prefix) | Khong tinh HTTP/2 headers |
| 100 lan goi (tham chieu bai giang) | 53 584 byte | 43 500 byte (~81%) | Co header HTTP/2 va khung nhung van gon hon |
| Toc do cung may (localhost) | Khong do trong lan chay nay | Khong do trong lan chay nay | Kich thuoc nho hon khong tu dong co nghia la nhanh hon |

## 4. Bang pha thu

| Thao tac | Du doan | Ket qua that | Giai thich |
| --- | --- | --- | --- |
| Tat `Grading.GrpcService` roi POST bai hop le | API tra `503 Service Unavailable` | `503` | Da dung server va goi REST; loi ket noi gRPC duoc quy ve 503 |
| POST thieu `answerText` | `400 Bad Request`, khong sap 500 | `400` | Gateway kiem tra DTO truoc khi tao message Protobuf |
| POST `answerText: null` | `400 Bad Request`, khong sap 500 | `400` | Chuoi Protobuf khong nhan null; API tu choi request truoc khi goi gRPC |
| Gui JSON hong | `400 Bad Request` | `400` | Minimal API tu choi body khong deserialize duoc |
| Gui POST khong co Content-Type | `415 Unsupported Media Type` | `415` | Endpoint chi bind body JSON |
| GET `http://localhost:5101/` bang HTTP/1.1 | Endpoint chi chap nhan HTTP/2 | `400` | Probe HTTP thong thuong da nhan 400; Kestrel cau hinh `Protocols: Http2` |
| Goi gRPC voi `student_id` rong | `InvalidArgument` | `InvalidArgument: Thieu student_id.` | Da chay Submission.GrpcClient voi student id rong |

## 5. Ket qua chay thuc te

- Build CalcGrpc: `dotnet build CalcGrpc.slnx` thanh cong, 0 loi.
- CalcGrpcClient voi CalcGrpcService dang chay tren `http://localhost:5200`: Add=30, Subtract=7, Multiply=56, Divide=25; Divide cho 0 tra `InvalidArgument`; deadline qua khu tra `DeadlineExceeded`; token huy tra `Cancelled`.
- Server streaming bang cuu chuong 7 gui du 10 dong. Streaming bang 9 voi delay 200 ms va deadline 500 ms nhan 3 dong roi dung voi `DeadlineExceeded`.
- Build GrpcSubmissionSystem: `dotnet build GrpcSubmissionSystem.slnx` thanh cong, 0 loi.
- Submission.GrpcClient goi truc tiep cong 5101: `GradeSubmission(SV001)` tra 8 diem; `GetSubmissionHistory(SV001)` tra 1 record trong lan chay do.
- REST tren cong 5000: GET `/` tra 200; bai hop le tra 200/score 8; bai `ok` tra score 3; body thieu/null `answerText` tra 400; JSON hong tra 400; thieu Content-Type tra 415.
- Khi dung Grading.GrpcService, POST bai hop le tra 503. Probe HTTP/1.1 toi cong 5101 tra 400. Build log co thong bao SDK `NETSDK1057` (SDK .NET 10 preview), nhung ca hai solution deu build thanh cong.
- Lich su duoc giu trong `GradingHistoryStore` trong bo nho tien trinh; restart grading service se xoa lich su. Day la kho demo phuc vu BT1, chua phai persistence san xuat.
