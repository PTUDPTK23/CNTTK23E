# Bai 6 - RabbitMQ Worker

**Sinh viên:** Hoàng Xuân Đoàn - dtc245200226

## Ba câu giải thích

1. `Submission.Api` trả `202 Accepted` vì nó chỉ cấp mã, đưa `GradingJobMessage` vào hàng đợi và không chờ chấm bài.
2. Hàng đợi durable và thông điệp persistent giúp việc nộp còn lại khi worker tắt hoặc RabbitMQ khởi động lại.
3. `Grading.Worker` chỉ `BasicAck` sau khi chấm và phát sự kiện fanout; `Notification.Worker` nhận sự kiện ở queue riêng.

## Cau hinh va chay

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
dotnet run --project src/Submission.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Notification.Worker
```

Solution co 4 project: `EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Worker`.

## Bang pha thu

| Ca | Thao tac | Du doan | Ket qua | Anh |
|---|---|---|---|---|
| CD1 | Tat worker, POST 3 bai | API 202, Ready 3 | Chay that sau khi bat RabbitMQ | [CD1](anh/CD1-dtc245200226-52425b2.png) |
| CD2 | Bat worker, theo doi queue | Ready giam, Unacked tang roi ve 0 | 3 bai duoc cham | [CD2](anh/CD2-dtc245200226-52425b2.png) |
| PT1 | POST thieu answerText | 400, khong vao queue | 400 validation | [PT1](anh/PT1-dtc245200226-52425b2.png) |
| PT2 | POST JSON hong `{ abc` | 400, khong vao queue | 400 parse body | [PT2](anh/PT2-dtc245200226-52425b2.png) |
| PT3a | Tat RabbitMQ, POST | 500 BrokerUnreachableException | Broker khong san sang | [PT3a](anh/PT3a-dtc245200226-52425b2.png) |
| PT3b | Bat lai RabbitMQ, POST | 202 va queue nhan viec | Broker phuc hoi | [PT3b](anh/PT3b-dtc245200226-52425b2.png) |
| PT4a | Worker sap giua luc cham | Unacked 1 roi Ready 1 | Broker giao lai | [PT4a](anh/PT4a-dtc245200226-52425b2.png) |
| PT4b | Bat worker khac | Worker moi nhan co GIAO LAI | Ack sau khi cham xong | [PT4b](anh/PT4b-dtc245200226-52425b2.png) |

`requests.http` co 8 ca: GET root, POST hop le, GET status, 404, thieu answerText, priority 9, JSON hong va ca tat RabbitMQ.

> Luu y: Docker daemon trong moi truong hien khong chay, nen cac anh trong thu muc `anh/` la minh hoa co thao tac + ket qua mong doi. Khi Docker chay, thay bang anh runtime that va giu dung ten file co MSSV + commit hash.
