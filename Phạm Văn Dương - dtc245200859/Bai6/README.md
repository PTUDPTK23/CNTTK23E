# Bai 6 - RabbitMQ va Worker Service

## Pham vi bai lam

1. `TaskQueueDemo` gom Producer va Worker trong mot project, gui JSON vao RabbitMQ va chi ACK sau khi xu ly xong.
2. `EduSubmit.Contracts` chua hop dong thong diep va ten queue dung chung cho API va worker.
3. `Submission.Api` nhan bai, xep viec vao RabbitMQ va tra `202 Accepted`; `Grading.Worker` cham bai o tien trinh nen va tra ket qua sau.

## Bon project

```text
Bai6/
|-- TaskQueueDemo/
|   `-- src/TaskQueueDemo/                 # 1 project
|-- EduSubmit/
|   |-- src/EduSubmit.Contracts/           # project 2
|   |-- src/Submission.Api/                # project 3
|   `-- src/Grading.Worker/                # project 4
|-- anh/
`-- .gitignore
```

## Lenh chay

Khoi dong RabbitMQ:

```powershell
docker start rabbitmq
Test-NetConnection localhost -Port 5672
```

Build TaskQueueDemo:

```powershell
cd "C:\Code_demo\CNTTK23E-fork\Phạm Văn Dương - dtc245200859\Bai6\TaskQueueDemo"
dotnet build .\TaskQueueDemo.slnx
```

Chay TaskQueueDemo o hai terminal:

```powershell
dotnet run --project .\src\TaskQueueDemo -- worker
dotnet run --project .\src\TaskQueueDemo -- producer 5
```

Build va chay EduSubmit:

```powershell
cd "C:\Code_demo\CNTTK23E-fork\Phạm Văn Dương - dtc245200859\Bai6\EduSubmit"
dotnet build .\AsyncQueueSubmissionSystem.slnx
dotnet run --project .\src\Grading.Worker
dotnet run --project .\src\Submission.Api --urls http://localhost:5000
```

Mo `EduSubmit/requests.http` bang REST Client. File co 8 ca test; POST hop le tra `202`, sau khi worker xu ly thi GET tra `graded`.

## Anh minh chung

Anh nop trong `anh/`: `CD1.png`, `CD2.png`, `PT1.png`, `PT2.png`, `PT3a.png`, `PT3b.png`, `PT4a.png`, `PT4b.png`. Moi anh can thay thao tac, ket qua, duong dan thu muc co MSSV va dong lenh `git rev-parse --short HEAD`; kich thuoc PNG/JPG khong qua 1 MB.

| Ma | Noi dung | Anh |
| --- | --- | --- |
| CD1 | TaskQueueDemo gui va xu ly JSON | ![CD1](anh/CD1.png) |
| CD2 | EduSubmit POST 202 va cham nen | ![CD2](anh/CD2.png) |
| PT1 | RabbitMQ va health check | ![PT1](anh/PT1.png) |
| PT2 | Request body rong, HTTP 400 | ![PT2](anh/PT2.png) |
| PT3a | POST bai hop le, HTTP 202 | ![PT3a](anh/PT3a.png) |
| PT3b | GET ket qua da cham, `graded` | ![PT3b](anh/PT3b.png) |
| PT4a | POST thieu du lieu, HTTP 400 | ![PT4a](anh/PT4a.png) |
| PT4b | GET ID khong ton tai, HTTP 404 | ![PT4b](anh/PT4b.png) |

Kiem tra truoc khi commit:

```powershell
git rev-parse --short HEAD
git status --short
```

