# Bai 6 - Phan 2: TaskQueueDemo

TaskQueueDemo gom Producer va Worker trong mot project: Producer mo connection/channel, khai bao queue va gui thong diep JSON; Worker nhan, xu ly va chi ACK sau khi lam xong.

## Chay RabbitMQ

```powershell
docker run -d --hostname rabbit --name rabbitmq `
  -p 5672:5672 -p 15672:15672 `
  rabbitmq:3-management
```

RabbitMQ su dung `guest/guest` tai `localhost:5672`.

## Build va chay

Chay trong `Bai6/TaskQueueDemo`:

```powershell
dotnet build TaskQueueDemo.slnx
dotnet run --project .\src\TaskQueueDemo -- worker
dotnet run --project .\src\TaskQueueDemo -- producer 5
```

Worker dung `prefetch=1`, `autoAck=false` va chi `BasicAckAsync` sau khi xu ly xong. Neu xu ly loi, thong diep duoc NACK va requeue.
