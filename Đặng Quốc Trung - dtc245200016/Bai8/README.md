# Bài thực hành 8 — OpsDemo và EduSubmit

**Sinh viên:** Đặng Quốc Trung — **MSSV:** `dtc245200016`  
**Nhánh:** `bai8-dtc245200016`

Bài này độc lập trong `Bai8`, không sửa Bai1–Bai7 hoặc DuAn.

## OpsDemo

WebApi (5000) gọi BackendWorker (5100), có health/readiness, config/status/jobs, retry backoff, fault modes và idempotency theo `Idempotency-Key`. Compose project `opsdemo-dtc245200016` dùng DNS `http://backendworker:8080`, multi-stage Dockerfile, healthcheck và `depends_on: service_healthy`.

## EduSubmit

RabbitMQ hostname `rmq-dtc245200016` (5672/15672), Submission.Api (5200), Notification.Api (5300), Grading.Worker, Analytics.Worker và RealtimeClient. Worker retry 1/2/4/8 giây; Submission phát kết quả qua RabbitMQ và SignalR; Notification chống trùng EventId.

## Chạy và kiểm thử

```powershell
docker info
git rev-parse --short HEAD
cd Bai8/OpsDemo; docker compose up -d --build; docker compose ps
cd ../EventDrivenNotificationSystem; docker compose --profile client up -d --build
dotnet build OpsDemo.slnx -v:q
dotnet build EventDrivenNotificationSystem.slnx -v:q
```

Đã build hai solution 0 warning/0 error; Ops containers healthy; REST 200/202; retry có thời gian chờ; idempotency lần hai trả `replayed=true`; EduSubmit client nhận điểm SignalR; worker/Analytics nhận sự kiện; dừng rồi bật lại worker/RabbitMQ phục hồi.

## Minh chứng

| Ảnh | Nội dung |
|---|---|
| B1 | Hai terminal BackendWorker/WebApi, MSSV và HEAD |
| B2 | Ops Compose healthy |
| B3 | Retry và HTTP 200 |
| B4 | EduSubmit Compose/RabbitMQ |
| B5 | Worker/Notification connections và logs |
| B6 | REST submission và Graded |
| PT1a/PT1b | Không khóa / có Idempotency-Key |
| PT2a/PT2b | Worker dừng / hoạt động lại |
| PT3a/PT3b | RabbitMQ dừng / phục hồi |
| PT4 | Sai hostname và retry |
| B7 | Analytics.Worker |

![B1](anh/B1.png)  
![B2](anh/B2.png)  
![B3](anh/B3.png)  
![B4](anh/B4.png)  
![B5](anh/B5.png)  
![B6](anh/B6.png)  
![PT1a](anh/PT1a.png)  
![PT1b](anh/PT1b.png)  
![PT2a](anh/PT2a.png)  
![PT2b](anh/PT2b.png)  
![PT3a](anh/PT3a.png)  
![PT3b](anh/PT3b.png)  
![PT4](anh/PT4.png)  
![B7](anh/B7.png)

## Requirement matrix

| Group | Verified content | Evidence |
|---|---|---|
| O1-O3 | solution, shared MSSV, BackendWorker and WebApi call | OpsDemo, B1 |
| O4-O6 | config precedence, health/readiness, fault modes and task store | B2, B3 |
| O7-O8 | multi-stage Dockerfiles, Compose DNS and healthchecks | B2 |
| O9-O11 | retry/backoff, idempotency and operational logs | B3, PT1a/PT1b, B7 |
| E1-E7 | EduSubmit copy, health, Dockerfiles, Compose, client and REST cases | B4-B6, requests.http |
| PT1-PT4 | idempotency, worker stop, broker stop/recovery, wrong hostname | PT1a/PT1b, PT2a/PT2b, PT3a/PT3b, PT4 |
| BT3/BT4 | RabbitMQ retry/restart/failure response and Analytics events | compose restart policy, B7 |

## Automated regression

Run both Compose stacks, then execute:

```powershell
powershell -ExecutionPolicy Bypass -File tests/smoke.ps1 -SkipCompose
```

The smoke test checks health/readiness, runtime MSSV, idempotency replay, retry after two HTTP 503 responses, submission 202 and a same-ID Graded notification. If RabbitMQ is unavailable, Submission.Api marks the submission `Failed` and returns HTTP 503 with a reason.

The branch history contains independent implementation, evidence, requests.http, regression, restart-policy and failure-path commits. No empty commits or rewritten history were used.

Ảnh được chụp từ desktop thật bằng PowerShell/System.Drawing, không dùng ảnh AI hay log dựng lại. PT4 chỉ override tạm `RabbitMq__HostName=wrong-rabbit`; cấu hình cuối không đổi. Không push/force-push/PR.
