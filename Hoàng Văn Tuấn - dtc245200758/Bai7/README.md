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
