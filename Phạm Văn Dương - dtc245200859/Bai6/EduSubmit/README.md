# Bai 6 - Phan 3: EduSubmit

## Ba cau giai thich

1. `Submission.Api` chi tiep nhan JSON, publish `SubmissionJob` vao RabbitMQ va tra `202 Accepted`, khong cho qua trinh cham bai ket thuc.
2. `Grading.Worker` doc job voi `autoAck=false`, cham theo toc do rieng va chi ACK sau khi da xu ly xong va phat `GradingResult`.
3. `EduSubmit.Contracts` giu hop dong JSON va ten queue dung chung giua API va worker, giup hai tien trinh doc duoc cung mot thong diep.

## Cau truc 4 project cua Bai 6

```text
Bai6/
├── TaskQueueDemo/                         # Producer va Worker trong mot project
│   └── src/TaskQueueDemo/
└── EduSubmit/
    ├── src/EduSubmit.Contracts/
    ├── src/Submission.Api/
    └── src/Grading.Worker/
```

Solution EduSubmit giu ten theo bai giang: `AsyncQueueSubmissionSystem.slnx`.

## Chay RabbitMQ

```powershell
docker run -d --hostname rabbit --name rabbitmq `
  -p 5672:5672 -p 15672:15672 `
  rabbitmq:3-management
```

## Build va chay EduSubmit

Chay trong `C:\Code_demo\Bai6\EduSubmit`:

```powershell
dotnet build AsyncQueueSubmissionSystem.slnx
dotnet run --project .\src\Grading.Worker
dotnet run --project .\src\Submission.Api --urls http://localhost:5000
```

Mo `requests.http` bang REST Client hoac dung PowerShell. API dung `202 Accepted`; sau khoang hai giay, GET lai submission se co `status: graded`, `score` va `feedback`.

## Bang pha thu va anh minh chung

Moi anh phai cho thay thao tac, ket qua, duong dan co `Pham Van Duong - dtc245200859/Bai6` va dong lenh `git rev-parse --short HEAD`.

| Ma | Ca pha thu | Ket qua mong doi | Anh |
| --- | --- | --- | --- |
| CD1 | TaskQueueDemo Producer/Worker | JSON duoc xu ly, ACK sau khi xong | ![CD1](../anh/CD1.png) |
| CD2 | EduSubmit API + Grading.Worker | POST 202, sau do graded | ![CD2](../anh/CD2.png) |
| PT1 | GET health check | HTTP 200 | ![PT1](../anh/PT1.png) |
| PT2 | POST body rong | HTTP 400 | ![PT2](../anh/PT2.png) |
| PT3a | POST bai hop le | HTTP 202 Accepted | ![PT3a](../anh/PT3a.png) |
| PT3b | GET bai sau khi worker cham | `status: graded` | ![PT3b](../anh/PT3b.png) |
| PT4a | POST thieu du lieu | HTTP 400 | ![PT4a](../anh/PT4a.png) |
| PT4b | GET ID khong ton tai | HTTP 404 | ![PT4b](../anh/PT4b.png) |

## Kiem tra Git

```powershell
cd "C:\Code_demo\CNTTK23E-fork\Phạm Văn Dương - dtc245200859\Bai6"
git rev-parse --short HEAD
git status --short
```

Khong dua `bin/` va `obj/` vao commit; `.gitignore` o goc Bai6 da loai tru hai thu muc nay.
