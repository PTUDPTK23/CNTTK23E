# Bai 7 - Event-driven va Pub/Sub

Sinh vien: Hoang Van Tuan - dtc245200758

Thu muc nay gom:

- `PubSubDemo`: publisher/ subscriber voi topic exchange.
- `EventDrivenNotificationSystem`: API nop bai, grading worker, notification API va SignalR client.

## Chuan bi

- .NET 10
- Docker Desktop
- RabbitMQ container:

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200758 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

## Build

```powershell
cd PubSubDemo
dotnet build

cd ..\EventDrivenNotificationSystem
dotnet build
```

## PubSubDemo

```powershell
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventSubscriber -- "user.*"
dotnet run --project src/EventSubscriber -- "#"
dotnet run --project src/EventPublisher
```

Che do test:

```powershell
dotnet run --project src/EventPublisher -- dup
dotnet run --project src/EventPublisher -- v2
dotnet run --project src/EventPublisher -- order.created 3
dotnet run --project src/EventPublisher -- order.created.v2
```

## EduSubmit 7.3

Chay 3 terminal:

```powershell
dotnet run --project src/Submission.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Notification.Api
```

Chay client:

```powershell
dotnet run --project src/Submission.RealtimeClient
```

Mo `requests.http` va chay 8 ca REST. Ma bai nop dau tien la `75801`.

## Minh chung thuc te

### Build va Pub/Sub

Anh chụp terminal sau khi build hai solution va chạy publisher với routing key
`order.created.3`. Kết quả cho thấy 3 sự kiện được phát thành công và không có
subscriber nào nhận vì chưa chạy subscriber.

![Build va Pub/Sub thuc te](anh/B2-PubSub-Current.png)

### Cau hinh RabbitMQ va chay publisher

Anh chụp terminal thiết lập biến môi trường RabbitMQ, chạy publisher và ghi nhận
ba sự kiện `order.created` được phát tới exchange.

![RabbitMQ va publisher thuc te](anh/B3-RabbitMQ-Queues-Current.png)

### Giao dien RabbitMQ Management

Hai ảnh dưới đây chụp giao diện quản trị RabbitMQ tại hai thời điểm khác nhau,
cho thấy node RabbitMQ đang hoạt động, 3 connections, 3 channels, 11 exchanges,
5 queues và 3 consumers.

![RabbitMQ Overview luc 09:08:41](anh/B3-RabbitMQ-Overview-090841.png)

![RabbitMQ Overview luc 09:10:35](anh/B3-RabbitMQ-Overview-091035.png)

Chi tiet build va trang thai RabbitMQ cung duoc luu tai
[`anh/Bai7-build-report.txt`](anh/Bai7-build-report.txt).

### B4 - Bon terminal EventDrivenNotificationSystem

Ca bon terminal duoc chay voi RabbitMQ credentials cua bai 7:

![Submission.Api](anh/B4-Submission.Api.png)

![Notification.Api](anh/B4-Notification.Api.png)

![Grading.Worker](anh/B4-Grading.Worker.png)

![Submission.RealtimeClient](anh/B4-RealtimeClient.png)

### B5 - RabbitMQ Connections

Anh truc tiep giao dien RabbitMQ Management, hien thi 3 connection dang running:

![RabbitMQ Connections](anh/B5-RabbitMQ-Connections.png)

### B6 - Case 5 trong requests.http

Anh tong hop VS Code `requests.http` voi Case 5 tra ve `200 Graded + score`.

![VS Code requests.http Case 5](anh/B6-Case5-Graded-VSCode.png)

Anh HTTP response truc tiep tu Notification.Api:

![HTTP response Case 5](anh/B6-Case5-Graded.png)

### PT1 - Wildcard routing

Ket qua thu nghiem:

- `order.*` nhan `order.created`.
- `user.*` khong nhan `order.created`.
- `#` nhan ca `order.created.3` va `order.created`.

![PT1 wildcard routing](anh/PT1-Wildcard-Routing.png)

### PT2a - Notification.Api offline

Notification.Api da dung; Grading.Worker van cham va gui event vao queue.
RabbitMQ hien thi `Ready: 1`, `Consumers: 0`.

![PT2a notification offline](anh/PT2a-Notification-Offine-Queue-Ready.png)

### PT2b - Notification.Api chay lai

Notification.Api khoi dong lai, nhan event ton dong va ack queue.
RabbitMQ hien thi `Ready: 0`, `Consumers: 1`.

![PT2b notification recovered](anh/PT2b-Notification-Recovered-Queue-Drained.png)

### PT3 - Routing key sai

`order.created.v2` co 3 word nen khong khop binding `order.*`, nhung van
duoc `#` nhan.

![PT3 routing key sai](anh/PT3-Wrong-Routing-Key.png)

### PT4 - Su kien trung lap

Publisher gui cung mot event ID hai lan. Subscriber chi xu ly lan dau va bo qua
lan thu hai.

![PT4 duplicate event](anh/PT4-Duplicate-Event.png)

### B7 - Analytics.Worker

Analytics.Worker la phan thuong, khong bat buoc. Bai 7 hien tai chua lam phan
nay.
