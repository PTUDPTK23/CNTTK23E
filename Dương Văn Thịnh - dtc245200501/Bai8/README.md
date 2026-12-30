# Bai 8 - Van hanh Docker Compose

Sinh vien: Duong Van Thinh

MSSV: `dtc245200501`

Bai lam gom hai phan:

- `OpsDemo`: WebApi, BackendWorker, retry, timeout, health check va idempotency.
- `EduSubmitCompose`: Submission.Api, Notification.Api, RabbitMQ, workers va realtime client.

## Chay

Trong moi thu muc project, tao `.env` tu `.env.example`, sau do chay:

```powershell
docker compose up --build -d
docker compose ps
```

Doc huong dan rieng trong `OpsDemo/README.md` va `EduSubmitCompose/README.md` de chay tung case va cac thu nghiem PT1-PT4. Cac file `.env` chua credential local khong duoc commit.

## Kiem tra

Da build thanh cong ca `OpsDemo.slnx` va `EventDrivenNotificationSystem.slnx`. Da chay Compose va kiem tra retry, idempotency, realtime notification, grading-worker outage, RabbitMQ outage va worker hostname sai.

Anh minh chung hien co trong cac thu muc `anh/` cua tung project.
