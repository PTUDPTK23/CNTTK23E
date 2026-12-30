# Bai 8 - EduSubmitCompose

Day la ban tich hop rieng tu source Bai 7; repository goc khong bi sua. MSSV trong `.env` va `src/EduSubmit.Contracts/StudentInfo.cs` la `dtc245200501`.

## Chay he thong

Tu thu muc `EduSubmitCompose`:

```powershell
Copy-Item .env.example .env
docker compose up --build -d
docker compose ps
docker compose logs -f rabbitmq submission-api notification-api grading-worker analytics-worker
```

Tao `.env` tu `.env.example` va doi password demo truoc khi chay. RabbitMQ Management: <http://localhost:15673>. Host dung cong AMQP `5673` va Management `15673` de tranh xung dot voi RabbitMQ Bai 7; cac container dung DNS `rabbitmq:5672`.

- Submission API: <http://localhost:5200>
- Notification API: <http://localhost:5300>

## Kiem tra B4-B6

- **B4 / E5:** `docker compose ps`, xac nhan RabbitMQ va hai API healthy, hai worker dang chay.
- **B5 / E6:** `docker compose run --rm realtime-client`. Client chay trong Compose, ket noi SignalR bang `notification-api:8080` va nop bai toi `submission-api:8080`. Mo tab Connections trong RabbitMQ Management de thay cac ket noi cua service.
- **B6 / E7:** trong `requests.http`, chay case 5 sau khi cap nhat `@id` bang `submissionId` tra ve tu POST. Response phai co `status: Graded` va `studentId: dtc245200501`.

Client SignalR cung co the chay rieng bang `docker compose run --rm --no-deps realtime-client`; hai API va RabbitMQ can san sang truoc khi chay.

## PT2 - dung Grading.Worker

```powershell
docker compose stop grading-worker
docker compose run --rm --no-deps realtime-client
docker compose run --rm --no-deps realtime-client
docker compose exec -T rabbitmq rabbitmqctl list_queues name messages_ready consumers
docker compose ps
```

Voi worker dung, ca hai job nam trong `edusubmit.grading.jobs` (`messages_ready=2`, `consumers=0`). Mo RabbitMQ Queues de chup PT2a. Khoi phuc:

```powershell
docker compose up -d --force-recreate grading-worker
docker compose logs --since=2m grading-worker
docker compose exec -T rabbitmq rabbitmqctl list_queues name messages_ready consumers
```

Da chay that: submission `50108` va `50109` duoc xu ly sau khi worker len lai; queue ve `messages_ready=0`, `consumers=1`. Anh PT2a/PT2b hien co trong `anh/`.

## PT3 - dung RabbitMQ

```powershell
docker compose stop rabbitmq
# Chay case 9 roi case 1 trong requests.http
docker compose ps
docker compose start rabbitmq
docker compose ps
```

Da chay that: case 9 negotiate va case 1 health van tra HTTP 200; POST luc RabbitMQ dung tra HTTP 500. Request hong tao submission `50110` nhung khong co graded notification (case 6 tra 404). Sau khi RabbitMQ healthy, submission `50111` duoc chap nhan va case 5 tra `Graded`, score 6, MSSV `dtc245200501`.

## PT4 - hostname RabbitMQ sai

Chay worker mot lan voi `RabbitMq__HostName=localhost` de thay loi ket noi toi `127.0.0.1:5672`:

```powershell
docker compose run --rm --no-deps -e RabbitMq__HostName=localhost grading-worker
```

Khoi phuc hostname Compose dung va xac nhan log worker:

```powershell
docker compose up -d --force-recreate grading-worker
docker compose logs --since=2m grading-worker
```

Ket qua da quan sat: worker voi host `localhost` thoat voi `BrokerUnreachableException`; worker duoc tao lai voi hostname `rabbitmq` va log dang nghe queue.

Anh minh chung da chup trong `anh/`:

- `B5_RabbitMQ_connections.png`, `B6_submission_50111_graded.png`.
- `PT2a_Grading_queue_pending.png`, `PT2b_Grading_queue_recovered.png`.

## Cau hinh

- RabbitMQ luu tren named volume `rabbitmq_data`; notification JSONL luu tren `notification_data`.
- Hai API co `/health` va Docker healthcheck rieng.
- Dung stack: `docker compose down`. Chi them `-v` neu chu dong muon xoa du lieu volume.
