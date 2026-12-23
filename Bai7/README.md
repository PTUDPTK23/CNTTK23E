# Bai 7 - PubSub va Event-Driven

## Sinh vien
- Ho ten: Thung Tuan Bang
- MSSV: DTC245200302
- RabbitMQ hostname: `rmq-dtc245200302`
- Event ID: `EVT-0302-xxxxxx`
- Submission ID dau tien: `30201`

## Cau truc
- `PubSubDemo`: bai toan topic exchange va publisher/subscriber.
- `EventDrivenNotificationSystem`: Submission API, grading worker, notification API, realtime client, analytics worker.

## Lenh
```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200302 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
cd "<duong-dan>/Bai7/PubSubDemo"
dotnet build PubSubDemo.slnx

cd "<duong-dan>/Bai7/EventDrivenNotificationSystem"
dotnet build EventDrivenNotificationSystem.slnx
```

## Chay PubSubDemo
```powershell
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventSubscriber -- "user.*"
dotnet run --project src/EventSubscriber -- "#"
dotnet run --project src/EventPublisher
```

## Chay EduSubmit 7.3
```powershell
dotnet run --project src/Submission.Api
dotnet run --project src/Notification.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Submission.RealtimeClient
dotnet run --project src/Analytics.Worker
```

## Ca pha thu

### PT1 - Wildcard
Du doan: `order.created.v2` khong khop `order.*` vi co 3 tu; khop `order.#` va `#`.
Ket qua: ghi sau khi chay va chup `anh/PT1.png`.

### PT2 - Hang doi bền
Du doan: tat Notification.Api thi hang doi notifications van giu event va Ready tang.
Ket qua: ghi sau khi khoi dong lai va chup `PT2a.png`, `PT2b.png`.

### PT3 - Routing key sai
Du doan: worker phat vao `submission.grade`, Notification.Api bind `submission.graded`, nen khong nhan duoc event va client het thoi gian 15 giay.
Ket qua: ghi sau khi chay va chup `PT3.png`; sau do sua lai routing key dung.

### PT4 - Kiem tra idempotency
Du doan: lan dau bo qua duplicate; lan sau bo comment thi cung 1 EventId duoc xu ly nhieu lan.
Ket qua: ghi sau hai lan phat `dup` va chup `PT4a.png`, `PT4b.png`.
