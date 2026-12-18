# Bai 6 - RabbitMQ va Worker Service

## Ba cau giai thich

1. `MessageSender` mo connection/channel, khai bao `task_queue` ben vung va gui thong diep JSON persistent; `TaskProcessor` nhan thong diep bang Worker Service.
2. Consumer dung `autoAck=false` va `prefetch=1`: `Ready` la message dang cho trong queue, con `Unacked` la message da giao cho worker nhung chua xu ly xong; chi ACK sau khi lam xong, neu loi thi NACK va requeue.
3. Nhieu `TaskProcessor` co the cung doc mot queue de RabbitMQ chia viec cho tung worker; neu them `Notification.Worker` can nhan moi su kien thi phai dung exchange va queue rieng, khong dung chung mot queue voi worker xu ly.

## Cau truc project

Toan Bai6 co 5 project:

```text
Bai6/
|-- TaskQueueDemo/
|   |-- src/MessageSender/                 # project 1 - console producer
|   `-- src/TaskProcessor/                 # project 2 - Worker Service consumer
|-- EduSubmit/
|   |-- src/EduSubmit.Contracts/           # project 3
|   |-- src/Submission.Api/                # project 4
|   `-- src/Grading.Worker/                # project 5
|-- anh/
`-- .gitignore
```

## Khoi dong RabbitMQ

```powershell
docker start rabbitmq
Test-NetConnection localhost -Port 5672
```

## Build va chay TaskQueueDemo

```powershell
cd "C:\Code_demo\CNTTK23E-fork\Pham Van Duong - dtc245200859\Bai6\TaskQueueDemo"
dotnet build .\TaskQueueDemo.slnx
```

Terminal 1:

```powershell
dotnet run --project .\src\TaskProcessor
```

Terminal 2:

```powershell
dotnet run --project .\src\MessageSender -- 5
```

## Build va chay EduSubmit

```powershell
cd "C:\Code_demo\CNTTK23E-fork\Pham Van Duong - dtc245200859\Bai6\EduSubmit"
dotnet build .\AsyncQueueSubmissionSystem.slnx
dotnet run --project .\src\Grading.Worker
dotnet run --project .\src\Submission.Api --urls http://localhost:5000
```

`Submission.Api` chi nhan va xep viec, tra `202 Accepted`; `Grading.Worker` cham bai o tien trinh nen. Mo `EduSubmit/requests.http` bang REST Client de chay 8 ca test.

## Anh minh chung

Anh nop trong `anh/`: `CD1.png`, `CD2.png`, `PT1.png`, `PT2.png`, `PT3a.png`, `PT3b.png`, `PT4a.png`, `PT4b.png`. Moi anh can thay thao tac, ket qua, duong dan co MSSV va dong lenh `git rev-parse --short HEAD`; kich thuoc PNG/JPG khong qua 1 MB.

| Ma | Noi dung | Anh |
| --- | --- | --- |
| CD1 | MessageSender gui JSON va TaskProcessor xu ly ACK | ![CD1](anh/CD1.png) |
| CD2 | EduSubmit POST 202 va Grading.Worker cham nen | ![CD2](anh/CD2.png) |
| PT1 | RabbitMQ va health check | ![PT1](anh/PT1.png) |
| PT2 | Build 2 project TaskQueueDemo | ![PT2](anh/PT2.png) |
| PT3a | POST bai hop le, HTTP 202 | ![PT3a](anh/PT3a.png) |
| PT3b | GET ket qua da cham, `graded` | ![PT3b](anh/PT3b.png) |
| PT4a | POST thieu du lieu, HTTP 400 | ![PT4a](anh/PT4a.png) |
| PT4b | GET ID khong ton tai, HTTP 404 | ![PT4b](anh/PT4b.png) |

Kiem tra truoc khi commit:

```powershell
git rev-parse --short HEAD
git status --short
```
