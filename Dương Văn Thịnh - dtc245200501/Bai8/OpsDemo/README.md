# OpsDemo - Bai 8

MSSV: `dtc245200501`

OpsDemo co `WebApi` goi `BackendWorker` qua HTTP. Co the chay hai tien trinh bang `dotnet run` hoac dung Docker Compose.

## Chay bang dotnet run

Mo hai terminal tai thu muc nay:

```powershell
dotnet run --project .\BackendWorker
```

```powershell
dotnet run --project .\WebApi
```

`BackendWorker` lang nghe cong 5100, `WebApi` cong 5000. Cac URL chinh: `/health`, `/health/ready`, `/api/config`, `/api/status`, `/api/jobs` va `/admin/fault`.

## Chay bang Docker Compose

```powershell
Copy-Item .env.example .env
docker compose up --build -d
docker compose ps
```

WebApi: `http://localhost:5000`; container goi BackendWorker qua `http://backendworker:5100`. Docker build context la thu muc OpsDemo de dua `StudentInfo.cs` dung chung vao ca hai image.

## Thu retry va timeout

Goi lan luot cac block trong `requests.http`:

- Cau hinh `fail` dem 2, roi goi case 4 `/api/status`: request thanh cong sau 3 lan thu.
- Cau hinh `slow` dem 1, tre 3000 ms: lan dau timeout sau 2 giay, request retry va thanh cong. Lan chay da do mat khoang 2.6 giay.
- Cau hinh `fail` dem 10: WebApi thu toi da 4 lan va tra HTTP 503.
- `DELETE /admin/fault` xoa cau hinh loi.

Moi request backend co timeout 2 giay, toi da 3 lan retry, backoff tang dan va gioi han tong 15 giay.

## PT1 - mat phan hoi va Idempotency-Key

1. Chay case 13 khong co `Idempotency-Key`: `lose-reply` lam backend nhan job nhung WebApi nhan 503, sau do WebApi gui lai. Chay case 16 de xem danh sach co hai job cung tieu de.
2. Chay case 15 co `Idempotency-Key: mssv-501`: retry van gui cung key, backend chi tao mot job. Chay case 16 de kiem tra.

Ket qua thuc te: khong key tao 2 job; co key tao 1 job. Danh sach va khoa idempotency nam trong bo nho, bi xoa khi worker restart.

Anh minh chung da chup trong `anh/`:

- `OpsDemo_case4_retry_success.png`: case 4 thanh cong sau 3 attempts.
- `OpsDemo_retry_exhausted_503.png`: retry het han muc va tra 503.
- `PT1a_no_idempotency_duplicate_jobs.png`: hai job cung tieu de khi thieu key.
- `PT1b_idempotency_single_job.png`: mot job khi co key.

## Dung va xem log

```powershell
docker compose logs -f webapi backendworker
docker compose stop backendworker
docker compose start backendworker
docker compose down
```

Health check `/health/ready` cua WebApi kiem tra ket noi toi BackendWorker; `/health` chi bao WebApi con song. Worker drain hang doi khi dung mem.
