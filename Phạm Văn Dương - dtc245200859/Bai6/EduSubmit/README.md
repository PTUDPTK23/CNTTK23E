# Bai 6 - Phan 3: EduSubmit

## Ba cau giai thich

1. `Submission.Api` chi tiep nhan JSON, publish `SubmissionJob` vao RabbitMQ va tra `202 Accepted`; API khong cho qua trinh cham bai ket thuc moi tra response.
2. `Grading.Worker` dung queue ben vung, `prefetch=1` va `autoAck=false`; `Ready` la message dang cho, `Unacked` la message da giao nhung chua ACK, va worker chi ACK sau khi da cham xong va phat `GradingResult`.
3. Nhieu worker co the cung doc mot queue de chia tai, moi message chi vao mot worker; neu co `Notification.Worker` can nhan moi su kien thi can exchange va queue rieng cho no de nhan mot ban sao cua moi su kien.

## Ba project cua EduSubmit

```text
EduSubmit/
|-- src/EduSubmit.Contracts/
|-- src/Submission.Api/
`-- src/Grading.Worker/
```

Hai project cua Phan 2 nam tai `../TaskQueueDemo/src/MessageSender` va `../TaskQueueDemo/src/TaskProcessor`.

Solution giu ten theo bai giang: `AsyncQueueSubmissionSystem.slnx`.

## Chay RabbitMQ

```powershell
docker start rabbitmq
Test-NetConnection localhost -Port 5672
```

## Build va chay EduSubmit

Chay trong thu muc `Bai6/EduSubmit`:

```powershell
dotnet build .\AsyncQueueSubmissionSystem.slnx
```

Terminal 1:

```powershell
dotnet run --project .\src\Grading.Worker
```

Terminal 2:

```powershell
dotnet run --project .\src\Submission.Api --urls http://localhost:5000
```

Mo `requests.http` bang REST Client. POST hop le tra `202 Accepted`; sau khoang hai giay, GET lai submission se co `status: graded`, `score` va `feedback`.

## Bang pha thu va anh minh chung

Moi request trong `requests.http` deu co dong `# Mong doi: ...`. Moi anh phai cho thay thao tac, ket qua, duong dan co MSSV va dong lenh `git rev-parse --short HEAD`; PNG/JPG khong qua 1 MB.

| Ma | Ca pha thu | Ket qua mong doi | Anh |
| --- | --- | --- | --- |
| PT1 | GET health check | HTTP 200 | ![PT1](../anh/PT1.png) |
| PT2 | POST body rong | HTTP 400 | ![PT2](../anh/PT2.png) |
| PT3a | POST bai hop le | HTTP 202 Accepted | ![PT3a](../anh/PT3a.png) |
| PT3b | GET bai sau khi worker cham | `status: graded` | ![PT3b](../anh/PT3b.png) |
| PT4a | POST thieu du lieu | HTTP 400 | ![PT4a](../anh/PT4a.png) |
| PT4b | GET ID khong ton tai | HTTP 404 | ![PT4b](../anh/PT4b.png) |
| PT5 | POST bai hop le ngan | HTTP 202 Accepted | ![CD2](../anh/CD2.png) |
| PT6 | GET lai bai da graded | HTTP 200, `graded` | ![PT3b](../anh/PT3b.png) |

## Kiem tra Git

```powershell
git rev-parse --short HEAD
git status --short
```
