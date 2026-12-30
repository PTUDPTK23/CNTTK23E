# Kết quả kiểm thử kỹ thuật Bài 8

Kết quả chương trình chạy thật ngày 30/12/2026. Tất cả ca dưới đây PASS. Bộ 14 ảnh màn hình thật đã được lưu trong `anh`; xem [danh sách ảnh](anh/README.md).

Hai solution build thành công, 0 Warning(s), 0 Error(s). SignalR.Client đã cập nhật lên 10.0.16. Đã build đủ image và kiểm tra hai hệ thống trong Docker Compose, gồm PT1–PT4 và BT4.

## OpsDemo chạy trực tiếp

* PASS status binh thuong

`json
{
  "student": "dtc235200025",
  "webapi": "ADMIN-PC",
  "elapsedMs": 655,
  "backend": {
    "student": "dtc235200025",
    "backend": "ADMIN-PC",
    "processId": 16560,
    "calls": 1,
    "tasksReceived": 0,
    "tasksProcessed": 0
  }
}
`

* PASS readiness

`json
"200 Healthy"
`

* PASS retry 2 lan 503 roi thanh cong

`json
{
  "student": "dtc235200025",
  "webapi": "ADMIN-PC",
  "elapsedMs": 1886,
  "backend": {
    "student": "dtc235200025",
    "backend": "ADMIN-PC",
    "processId": 16560,
    "calls": 4,
    "tasksReceived": 0,
    "tasksProcessed": 0
  }
}
`

* PASS timeout 2s roi retry

`json
{
  "student": "dtc235200025",
  "webapi": "ADMIN-PC",
  "elapsedMs": 2540,
  "backend": {
    "student": "dtc235200025",
    "backend": "ADMIN-PC",
    "processId": 16560,
    "calls": 6,
    "tasksReceived": 0,
    "tasksProcessed": 0
  }
}
`

* PASS loi keo dai tra 503

`json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.4",
  "title": "Backend khong tra loi",
  "status": 503,
  "detail": "Da thu toi da 4 lan trong 4770 ms. Loi cuoi: HttpRequestException"
}
`

* PASS PT1a tao 2 task cung job

`json
{
  "job": {
    "student": "dtc235200025",
    "jobId": 2501,
    "idempotencyKey": "",
    "elapsedMs": 1361,
    "backend": {
      "taskNo": 2,
      "jobId": 2501,
      "title": "PT1a khong khoa",
      "backend": "ADMIN-PC",
      "replay": false
    }
  },
  "tasks": [
    {
      "taskNo": 1,
      "jobId": 2501,
      "title": "PT1a khong khoa",
      "done": false
    },
    {
      "taskNo": 2,
      "jobId": 2501,
      "title": "PT1a khong khoa",
      "done": false
    }
  ]
}
`

* PASS PT1b chi 1 task replay true

`json
{
  "job": {
    "student": "dtc235200025",
    "jobId": 2502,
    "idempotencyKey": "dtc235200025-test-integration",
    "elapsedMs": 826,
    "backend": {
      "taskNo": 3,
      "jobId": 2502,
      "title": "PT1b co khoa",
      "backend": "ADMIN-PC",
      "replay": true
    }
  },
  "tasks": [
    {
      "taskNo": 3,
      "jobId": 2502,
      "title": "PT1b co khoa",
      "done": false
    }
  ]
}
`

* PASS JSON hong 400

`json
400
`

* PASS loi mot phan live=200 ready=503

`json
{
  "liveness": 200,
  "readiness": 503
}
`

## EduSubmit chạy trực tiếp với RabbitMQ Compose

* PASS client nhan diem qua SignalR

`json
"[dtc235200025] Da ket noi SignalR: http://localhost:5300/hubs/submissions\n[dtc235200025] [09:58:00] Da nop submission 2501, status=Processing\n[dtc235200025] Dang theo doi submission:2501, cho toi da 15 giay...\n[dtc235200025] [09:58:02] SignalR: submission 2501 da cham xong, score=8\n"
`

* PASS nop bai 202 Processing

`json
{
  "submissionId": 2502,
  "status": "Processing",
  "statusUrl": "/api/submissions/2502"
}
`

* PASS notification 200 Graded

`json
{
  "submissionId": 2502,
  "studentId": "dtc235200025",
  "score": 8,
  "status": "Graded",
  "gradedAt": "2026-12-30T02:58:04.4234176+00:00"
}
`

* PASS Submission.Api van Processing

`json
{
  "submissionId": 2502,
  "status": "Processing"
}
`

* PASS bai khong ton tai 404

`json
404
`

* PASS JSON hong 400

`json
400
`

* PASS PT2 nhan bai khi worker tat

`json
{
  "submissionId": 2503,
  "status": "Processing",
  "statusUrl": "/api/submissions/2503"
}
`

* PASS PT2 nhan bai khi worker tat

`json
{
  "submissionId": 2504,
  "status": "Processing",
  "statusUrl": "/api/submissions/2504"
}
`

* PASS PT2 nhan bai khi worker tat

`json
{
  "submissionId": 2505,
  "status": "Processing",
  "statusUrl": "/api/submissions/2505"
}
`

* PASS PT2 chua co diem khi worker tat

`json
[
  2503,
  2504,
  2505
]
`

* PASS PT2 bat lai worker cham het job cho

`json
[
  {
    "submissionId": 2503,
    "studentId": "dtc235200025",
    "score": 8,
    "status": "Graded",
    "gradedAt": "2026-12-30T02:58:10.0808418+00:00"
  },
  {
    "submissionId": 2504,
    "studentId": "dtc235200025",
    "score": 8,
    "status": "Graded",
    "gradedAt": "2026-12-30T02:58:12.1265715+00:00"
  },
  {
    "submissionId": 2505,
    "studentId": "dtc235200025",
    "score": 8,
    "status": "Graded",
    "gradedAt": "2026-12-30T02:58:14.1335336+00:00"
  }
]
`

## OpsDemo trong Docker Compose

* PASS B2 cau hinh Docker

`json
{
  "student": "dtc235200025",
  "runMode": "docker-compose",
  "backendUrl": "http://backendworker:8080",
  "machine": "a08342e95d79"
}
`

* PASS hai container ten may khac nhau

`json
{
  "student": "dtc235200025",
  "webapi": "a08342e95d79",
  "elapsedMs": 154,
  "backend": {
    "student": "dtc235200025",
    "backend": "a134d77d6e56",
    "processId": 1,
    "calls": 1,
    "tasksReceived": 0,
    "tasksProcessed": 0
  }
}
`

* PASS B3 retry Docker

`json
{
  "student": "dtc235200025",
  "webapi": "a08342e95d79",
  "elapsedMs": 1927,
  "backend": {
    "student": "dtc235200025",
    "backend": "a134d77d6e56",
    "processId": 1,
    "calls": 4,
    "tasksReceived": 0,
    "tasksProcessed": 0
  }
}
`

* PASS PT1a

`json
{
  "job": {
    "student": "dtc235200025",
    "jobId": 2501,
    "idempotencyKey": "",
    "elapsedMs": 515,
    "backend": {
      "taskNo": 2,
      "jobId": 2501,
      "title": "Kiem thu container",
      "backend": "a134d77d6e56",
      "replay": false
    }
  },
  "tasks": [
    {
      "taskNo": 1,
      "jobId": 2501,
      "title": "Kiem thu container",
      "done": false
    },
    {
      "taskNo": 2,
      "jobId": 2501,
      "title": "Kiem thu container",
      "done": false
    }
  ]
}
`

* PASS PT1b

`json
{
  "job": {
    "student": "dtc235200025",
    "jobId": 2502,
    "idempotencyKey": "dtc235200025-compose-test",
    "elapsedMs": 714,
    "backend": {
      "taskNo": 3,
      "jobId": 2502,
      "title": "Kiem thu container",
      "backend": "a134d77d6e56",
      "replay": true
    }
  },
  "tasks": [
    {
      "taskNo": 3,
      "jobId": 2502,
      "title": "Kiem thu container",
      "done": false
    }
  ]
}
`

* PASS O11 dung em

`json
"backendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan GET /api/work lan 1 (loi gia lap: none)\nbackendworker-1  | warn: Program[0]\nbackendworker-1  |       [dtc235200025] BAT loi gia lap: fail x 2 lan (delay 3000 ms)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan GET /api/work lan 2 (loi gia lap: fail)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan GET /api/work lan 3 (loi gia lap: fail)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan GET /api/work lan 4 (loi gia lap: none)\nbackendworker-1  | warn: Program[0]\nbackendworker-1  |       [dtc235200025] BAT loi gia lap: lose-reply x 1 lan (delay 3000 ms)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan POST /api/tasks job=2501 key=(khong co) -> task #1\nbackendworker-1  | warn: Program[0]\nbackendworker-1  |       [dtc235200025] Da xu ly task #1 nhung GIA LAP MAT PHAN HOI (tra 500)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan POST /api/tasks job=2501 key=(khong co) -> task #2\nbackendworker-1  | warn: Program[0]\nbackendworker-1  |       [dtc235200025] BAT loi gia lap: lose-reply x 1 lan (delay 3000 ms)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan POST /api/tasks job=2502 key=dtc235200025-compose-test -> task #3\nbackendworker-1  | warn: Program[0]\nbackendworker-1  |       [dtc235200025] Da xu ly task #3 nhung GIA LAP MAT PHAN HOI (tra 500)\nbackendworker-1  | info: Program[0]\nbackendworker-1  |       [dtc235200025] Nhan POST /api/tasks job=2502 key=dtc235200025-compose-test -> task #3 (TRUNG KHOA - tra lai ket qua cu)\nbackendworker-1  | info: Microsoft.Hosting.Lifetime[0]\nbackendworker-1  |       Application is shutting down...\nbackendworker-1  | info: DemoWorkerService[0]\nbackendworker-1  |       [dtc235200025] Worker dang dung (SIGTERM)... xu ly not 3 task, da xu ly 3 task. Tam biet!\n"
`

* PASS O11 SIGKILL exit 137

`json
"{\"Command\":\"\\\"dotnet BackendWorke…\\\"\",\"CreatedAt\":\"2026-12-30 10:02:12 +0700 +07\",\"Engine\":\"\",\"ExitCode\":137,\"Health\":\"\",\"ID\":\"a134d77d6e56\",\"Image\":\"opsdemo-dtc235200025-backendworker\",\"Labels\":\"com.docker.compose.depends_on=,com.docker.compose.image=sha256:5eb7ef536debed132222dab0af05f455fcf173bc049104e5cefd066f1a332bee,com.docker.compose.project=opsdemo-dtc235200025,com.docker.compose.project.config_files=D:\\\\Ky2_year3\\\\PTUD_PhanTan\\\\bai8\\\\OpsDemo\\\\compose.yaml,com.docker.compose.project.working_dir=D:\\\\Ky2_year3\\\\PTUD_PhanTan\\\\bai8\\\\OpsDemo,desktop.docker.io/ports/8080/tcp=:5100,com.docker.compose.container-number=1,com.docker.compose.oneoff=False,com.docker.compose.service=backendworker,com.docker.compose.version=5.8.1,desktop.docker.io/ports.scheme=v2,org.opencontainers.image.version=24.04,com.docker.compose.config-hash=d8e5b192e78eddf155b5bb794f992ea242f1e055f12b1e6bf20c108f5b7b7c33\",\"LocalVolumes\":\"0\",\"Mounts\":\"\",\"Name\":\"opsdemo-dtc235200025-backendworker-1\",\"Names\":\"opsdemo-dtc235200025-backendworker-1\",\"Networks\":\"opsdemo-dtc235200025_default\",\"Ports\":\"\",\"Project\":\"opsdemo-dtc235200025\",\"Publishers\":[],\"RunningFor\":\"37 seconds ago\",\"Service\":\"backendworker\",\"Size\":\"0B\",\"State\":\"exited\",\"Status\":\"Exited (137) Less than a second ago\"}\n{\"Command\":\"\\\"dotnet WebApi.dll\\\"\",\"CreatedAt\":\"2026-12-30 10:02:12 +0700 +07\",\"Engine\":\"\",\"ExitCode\":0,\"Health\":\"healthy\",\"ID\":\"a08342e95d79\",\"Image\":\"opsdemo-dtc235200025-webapi\",\"Labels\":\"com.docker.compose.config-hash=0540a8cddc7242f02d68950b17f2e0b600f70a1c5dcd2516a29ac060c0a5da5d,com.docker.compose.container-number=1,com.docker.compose.image=sha256:a08b5b6bfb7c52d0578a0fdfe87167a3ed1a51f5c7d1c655cbe337fb3af4c943,com.docker.compose.project.working_dir=D:\\\\Ky2_year3\\\\PTUD_PhanTan\\\\bai8\\\\OpsDemo,com.docker.compose.service=webapi,desktop.docker.io/ports.scheme=v2,org.opencontainers.image.version=24.04,com.docker.compose.depends_on=backendworker:service_healthy:false,com.docker.compose.oneoff=False,com.docker.compose.project=opsdemo-dtc235200025,com.docker.compose.project.config_files=D:\\\\Ky2_year3\\\\PTUD_PhanTan\\\\bai8\\\\OpsDemo\\\\compose.yaml,com.docker.compose.version=5.8.1,desktop.docker.io/ports/8080/tcp=:5000\",\"LocalVolumes\":\"0\",\"Mounts\":\"\",\"Name\":\"opsdemo-dtc235200025-webapi-1\",\"Names\":\"opsdemo-dtc235200025-webapi-1\",\"Networks\":\"opsdemo-dtc235200025_default\",\"Ports\":\"0.0.0.0:5000-\\u003e8080/tcp, [::]:5000-\\u003e8080/tcp\",\"Project\":\"opsdemo-dtc235200025\",\"Publishers\":[{\"URL\":\"0.0.0.0\",\"TargetPort\":8080,\"PublishedPort\":5000,\"Protocol\":\"tcp\"},{\"URL\":\"::\",\"TargetPort\":8080,\"PublishedPort\":5000,\"Protocol\":\"tcp\"}],\"RunningFor\":\"37 seconds ago\",\"Service\":\"webapi\",\"Size\":\"0B\",\"State\":\"running\",\"Status\":\"Up 30 seconds (healthy)\"}\n"
`

## EduSubmit trong Docker Compose

* PASS B4 bon container ba healthy

`json
[
  {
    "Command": "\"dotnet Grading.Work…\"",
    "CreatedAt": "2026-12-30 10:02:58 +0700 +07",
    "Engine": "",
    "ExitCode": 0,
    "Health": "",
    "ID": "b20ea0981387",
    "Image": "edusubmit/grading-worker:bai8",
    "Labels": "com.docker.compose.project.working_dir=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose,com.docker.compose.service=grading-worker,com.docker.compose.version=5.8.1,com.docker.compose.config-hash=23ae74217ca89cc02a16862eb5709f1a48f71ff7bd6dbf7ca3efe622441df098,com.docker.compose.container-number=1,com.docker.compose.image=sha256:9fa650ba81d57b873700da158a60e9b84ffb3ca8bebd5950bd8dd6ecf432db56,com.docker.compose.oneoff=False,com.docker.compose.project.config_files=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose\\compose.yaml,desktop.docker.io/ports.scheme=v2,org.opencontainers.image.version=24.04,com.docker.compose.depends_on=rabbitmq:service_healthy:false,com.docker.compose.project=edusubmit-dtc235200025",
    "LocalVolumes": "0",
    "Mounts": "",
    "Name": "edusubmit-dtc235200025-grading-worker-1",
    "Names": "edusubmit-dtc235200025-grading-worker-1",
    "Networks": "edusubmit-dtc235200025_default",
    "Ports": "",
    "Project": "edusubmit-dtc235200025",
    "Publishers": [],
    "RunningFor": "6 seconds ago",
    "Service": "grading-worker",
    "Size": "0B",
    "State": "running",
    "Status": "Up 5 seconds"
  },
  {
    "Command": "\"dotnet Notification…\"",
    "CreatedAt": "2026-12-30 10:02:58 +0700 +07",
    "Engine": "",
    "ExitCode": 0,
    "Health": "healthy",
    "ID": "505afaf2d309",
    "Image": "edusubmit/notification-api:bai8",
    "Labels": "desktop.docker.io/ports/8080/tcp=:5300,com.docker.compose.config-hash=b27f2dc567e2803776206680eab4140348b478b7cc905242dd68578d2f7dec0b,com.docker.compose.depends_on=rabbitmq:service_healthy:false,com.docker.compose.image=sha256:1b27f0bfe3e8e81450eae50422f242f34ecef4983d6c2f152c693fff2eeb3a3b,com.docker.compose.oneoff=False,com.docker.compose.project.config_files=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose\\compose.yaml,desktop.docker.io/ports.scheme=v2,org.opencontainers.image.version=24.04,com.docker.compose.container-number=1,com.docker.compose.project=edusubmit-dtc235200025,com.docker.compose.project.working_dir=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose,com.docker.compose.service=notification-api,com.docker.compose.version=5.8.1",
    "LocalVolumes": "0",
    "Mounts": "",
    "Name": "edusubmit-dtc235200025-notification-api-1",
    "Names": "edusubmit-dtc235200025-notification-api-1",
    "Networks": "edusubmit-dtc235200025_default",
    "Ports": "0.0.0.0:5300->8080/tcp, [::]:5300->8080/tcp",
    "Project": "edusubmit-dtc235200025",
    "Publishers": [
      {
        "URL": "0.0.0.0",
        "TargetPort": 8080,
        "PublishedPort": 5300,
        "Protocol": "tcp"
      },
      {
        "URL": "::",
        "TargetPort": 8080,
        "PublishedPort": 5300,
        "Protocol": "tcp"
      }
    ],
    "RunningFor": "6 seconds ago",
    "Service": "notification-api",
    "Size": "0B",
    "State": "running",
    "Status": "Up 5 seconds (healthy)"
  },
  {
    "Command": "\"docker-entrypoint.s…\"",
    "CreatedAt": "2026-12-30 09:55:15 +0700 +07",
    "Engine": "",
    "ExitCode": 0,
    "Health": "healthy",
    "ID": "0de8b2f04577",
    "Image": "rabbitmq:3-management",
    "Labels": "com.docker.compose.image=sha256:9cfb7e92ae7d296aec4d1ae799e431209f7ed57d55f9c929d95667d0ccf1c920,com.docker.compose.project=edusubmit-dtc235200025,com.docker.compose.project.config_files=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose\\compose.yaml,com.docker.compose.version=5.8.1,org.opencontainers.image.ref.name=ubuntu,com.docker.compose.project.working_dir=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose,com.docker.compose.service=rabbitmq,desktop.docker.io/ports.scheme=v2,desktop.docker.io/ports/15672/tcp=:15672,com.docker.compose.container-number=1,org.opencontainers.image.version=24.04,com.docker.compose.config-hash=f6b6e1ca2472e933b8d32ca7515e9e8fb1d15815773243b39958e62c8b1c8314,com.docker.compose.depends_on=,com.docker.compose.oneoff=False,desktop.docker.io/ports/5672/tcp=:5672",
    "LocalVolumes": "1",
    "Mounts": "24e5112ba76ba5…",
    "Name": "edusubmit-dtc235200025-rabbitmq-1",
    "Names": "edusubmit-dtc235200025-rabbitmq-1",
    "Networks": "edusubmit-dtc235200025_default",
    "Ports": "0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp",
    "Project": "edusubmit-dtc235200025",
    "Publishers": [
      {
        "URL": "0.0.0.0",
        "TargetPort": 5672,
        "PublishedPort": 5672,
        "Protocol": "tcp"
      },
      {
        "URL": "::",
        "TargetPort": 5672,
        "PublishedPort": 5672,
        "Protocol": "tcp"
      },
      {
        "URL": "0.0.0.0",
        "TargetPort": 15672,
        "PublishedPort": 15672,
        "Protocol": "tcp"
      },
      {
        "URL": "::",
        "TargetPort": 15672,
        "PublishedPort": 15672,
        "Protocol": "tcp"
      }
    ],
    "RunningFor": "7 minutes ago",
    "Service": "rabbitmq",
    "Size": "0B",
    "State": "running",
    "Status": "Up 7 minutes (healthy)"
  },
  {
    "Command": "\"dotnet Submission.A…\"",
    "CreatedAt": "2026-12-30 10:02:58 +0700 +07",
    "Engine": "",
    "ExitCode": 0,
    "Health": "healthy",
    "ID": "972d58df66b7",
    "Image": "edusubmit/submission-api:bai8",
    "Labels": "com.docker.compose.depends_on=rabbitmq:service_healthy:false,com.docker.compose.project=edusubmit-dtc235200025,com.docker.compose.project.working_dir=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose,com.docker.compose.service=submission-api,com.docker.compose.version=5.8.1,com.docker.compose.image=sha256:3a17a731d6d037850fad87352ab9e37ca451948bb8daa6e1a8b502ef5340e06c,com.docker.compose.oneoff=False,com.docker.compose.project.config_files=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose\\compose.yaml,desktop.docker.io/ports.scheme=v2,desktop.docker.io/ports/8080/tcp=:5200,org.opencontainers.image.version=24.04,com.docker.compose.config-hash=882127d6192ffcfb9ab99a12c250b78127573b9970d7175d41096f2409944365,com.docker.compose.container-number=1",
    "LocalVolumes": "0",
    "Mounts": "",
    "Name": "edusubmit-dtc235200025-submission-api-1",
    "Names": "edusubmit-dtc235200025-submission-api-1",
    "Networks": "edusubmit-dtc235200025_default",
    "Ports": "0.0.0.0:5200->8080/tcp, [::]:5200->8080/tcp",
    "Project": "edusubmit-dtc235200025",
    "Publishers": [
      {
        "URL": "0.0.0.0",
        "TargetPort": 8080,
        "PublishedPort": 5200,
        "Protocol": "tcp"
      },
      {
        "URL": "::",
        "TargetPort": 8080,
        "PublishedPort": 5200,
        "Protocol": "tcp"
      }
    ],
    "RunningFor": "6 seconds ago",
    "Service": "submission-api",
    "Size": "0B",
    "State": "running",
    "Status": "Up 5 seconds (healthy)"
  }
]
`

* PASS B5 client SignalR trong container

`json
"[dtc235200025] Da ket noi SignalR: http://notification-api:8080/hubs/submissions\n[dtc235200025] [03:03:05] Da nop submission 2501, status=Processing\n[dtc235200025] Dang theo doi submission:2501, cho toi da 15 giay...\n[dtc235200025] [03:03:07] SignalR: submission 2501 da cham xong, score=8\n Container edusubmit-dtc235200025-rabbitmq-1 Running \n Container edusubmit-dtc235200025-submission-api-1 Running \n Container edusubmit-dtc235200025-notification-api-1 Running \n Container edusubmit-dtc235200025-grading-worker-1 Running \n Container edusubmit-dtc235200025-rabbitmq-1 Waiting \n Container edusubmit-dtc235200025-rabbitmq-1 Healthy \n Container edusubmit-dtc235200025-realtime-client-run-bbd6657eab4d Creating \n Container edusubmit-dtc235200025-realtime-client-run-bbd6657eab4d Created \n"
`

* PASS B6 HTTP Graded

`json
{
  "submissionId": 2502,
  "studentId": "dtc235200025",
  "score": 8,
  "status": "Graded",
  "gradedAt": "2026-12-30T03:03:10.0008137+00:00"
}
`

* PASS PT2a Ready=3 Consumers=0

`json
{
  "name": "edusubmit.grading.jobs",
  "messages_ready": 3,
  "consumers": 0
}
`

* PASS PT2b cham het ba job cho

`json
[
  {
    "submissionId": 2503,
    "studentId": "dtc235200025",
    "score": 8,
    "status": "Graded",
    "gradedAt": "2026-12-30T03:03:18.3913708+00:00"
  },
  {
    "submissionId": 2504,
    "studentId": "dtc235200025",
    "score": 8,
    "status": "Graded",
    "gradedAt": "2026-12-30T03:03:20.4202373+00:00"
  },
  {
    "submissionId": 2505,
    "studentId": "dtc235200025",
    "score": 8,
    "status": "Graded",
    "gradedAt": "2026-12-30T03:03:22.4298566+00:00"
  }
]
`

* PASS PT3a publish loi nhung liveness 200

`json
{
  "postStatus": 500,
  "liveness": 200,
  "body": ""
}
`

* PASS PT3b ket noi tu phuc hoi

`json
"[dtc235200025] Da ket noi SignalR: http://notification-api:8080/hubs/submissions\n[dtc235200025] [03:03:57] Da nop submission 2507, status=Processing\n[dtc235200025] Dang theo doi submission:2507, cho toi da 15 giay...\n[dtc235200025] [03:03:59] SignalR: submission 2507 da cham xong, score=8\n Container edusubmit-dtc235200025-notification-api-1 Running \n Container edusubmit-dtc235200025-grading-worker-1 Running \n Container edusubmit-dtc235200025-rabbitmq-1 Running \n Container edusubmit-dtc235200025-submission-api-1 Running \n Container edusubmit-dtc235200025-rabbitmq-1 Waiting \n Container edusubmit-dtc235200025-rabbitmq-1 Healthy \n Container edusubmit-dtc235200025-realtime-client-run-8bf26411fb0c Creating \n Container edusubmit-dtc235200025-realtime-client-run-8bf26411fb0c Created \n"
`

* PASS PT4 localhost lam worker thoat

`json
{
  "container": {
    "Command": "\"dotnet Grading.Work…\"",
    "CreatedAt": "2026-12-30 10:04:00 +0700 +07",
    "Engine": "",
    "ExitCode": 139,
    "Health": "",
    "ID": "66e8490a97bf",
    "Image": "edusubmit/grading-worker:bai8",
    "Labels": "com.docker.compose.service=grading-worker,org.opencontainers.image.version=24.04,com.docker.compose.depends_on=rabbitmq:service_healthy:false,com.docker.compose.image=sha256:9fa650ba81d57b873700da158a60e9b84ffb3ca8bebd5950bd8dd6ecf432db56,com.docker.compose.oneoff=False,com.docker.compose.project=edusubmit-dtc235200025,com.docker.compose.project.working_dir=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose,com.docker.compose.replace=grading-worker-1,com.docker.compose.version=5.8.1,desktop.docker.io/ports.scheme=v2,com.docker.compose.config-hash=cee508e69c471aa98ad71cd9e0d173ef4ca9ffc16c882f2418e189040408017f,com.docker.compose.container-number=1,com.docker.compose.project.config_files=D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\EduSubmitCompose\\compose.yaml,D:\\Ky2_year3\\PTUD_PhanTan\\bai8\\.tools\\compose.localhost.yaml",
    "LocalVolumes": "0",
    "Mounts": "",
    "Name": "edusubmit-dtc235200025-grading-worker-1",
    "Names": "edusubmit-dtc235200025-grading-worker-1",
    "Networks": "edusubmit-dtc235200025_default",
    "Ports": "",
    "Project": "edusubmit-dtc235200025",
    "Publishers": [],
    "RunningFor": "5 seconds ago",
    "Service": "grading-worker",
    "Size": "0B",
    "State": "exited",
    "Status": "Exited (139) 4 seconds ago"
  },
  "logs": "grading-worker-1  | Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable\ngrading-worker-1  |  ---> System.AggregateException: One or more errors occurred. (Connection failed, host 127.0.0.1:5672)\ngrading-worker-1  |  ---> RabbitMQ.Client.Exceptions.ConnectFailureException: Connection failed, host 127.0.0.1:5672\ngrading-worker-1  |  ---> System.Net.Sockets.SocketException (111): Connection refused\ngrading-worker-1  |    at System.Net.Sockets.Socket.AwaitableSocketAsyncEventArgs.ThrowException(SocketError error, CancellationToken cancellationToken)\ngrading-worker-1  |    at System.Net.Sockets.Socket.AwaitableSocketAsyncEventArgs.System.Threading.Tasks.Sources.IValueTaskSource.GetResult(Int16 token)\ngrading-worker-1  |    at System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c.<.cctor>b__4_0(Object state)\ngrading-worker-1  | --- End of stack trace from previous location ---\ngrading-worker-1  |    at RabbitMQ.Client.Impl.SocketFactory.ConnectUsingAddressFamilyAsync(IPEndPoint endpoint, Func`2 socketFactory, AddressFamily family, TimeSpan connectionTimeout, CancellationToken cancellationToken)\ngrading-worker-1  |    --- End of inner exception stack trace ---\ngrading-worker-1  |    at RabbitMQ.Client.Impl.SocketFactory.ConnectUsingAddressFamilyAsync(IPEndPoint endpoint, Func`2 socketFactory, AddressFamily family, TimeSpan connectionTimeout, CancellationToken cancellationToken)\ngrading-worker-1  |    at RabbitMQ.Client.Impl.SocketFactory.OpenAsync(AmqpTcpEndpoint amqpTcpEndpoint, Func`2 socketFactory, TimeSpan connectionTimeout, CancellationToken cancellationToken)\ngrading-worker-1  |    at RabbitMQ.Client.Impl.SocketFrameHandler.CreateAsync(AmqpTcpEndpoint amqpTcpEndpoint, Func`2 socketFactory, TimeSpan connectionTimeout, CancellationToken cancellationToken)\ngrading-worker-1  |    at RabbitMQ.Client.ConnectionFactory.CreateFrameHandlerAsync(AmqpTcpEndpoint endpoint, CancellationToken cancellationToken)\ngrading-worker-1  |    at RabbitMQ.Client.EndpointResolverExtensions.SelectOneAsync[T](IEndpointResolver resolver, Func`3 selector, CancellationToken cancellationToken)\ngrading-worker-1  |    --- End of inner exception stack trace ---\ngrading-worker-1  |    at RabbitMQ.Client.EndpointResolverExtensions.SelectOneAsync[T](IEndpointResolver resolver, Func`3 selector, CancellationToken cancellationToken)\ngrading-worker-1  |    at RabbitMQ.Client.Framing.AutorecoveringConnection.CreateAsync(ConnectionConfig config, IEndpointResolver endpoints, CancellationToken cancellationToken)\ngrading-worker-1  |    at RabbitMQ.Client.ConnectionFactory.CreateConnectionAsync(IEndpointResolver endpointResolver, String clientProvidedName, CancellationToken cancellationToken)\ngrading-worker-1  |    --- End of inner exception stack trace ---\ngrading-worker-1  |    at RabbitMQ.Client.ConnectionFactory.CreateConnectionAsync(IEndpointResolver endpointResolver, String clientProvidedName, CancellationToken cancellationToken)\ngrading-worker-1  |    at Program.<Main>$(String[] args) in /src/Grading.Worker/Program.cs:line 11\ngrading-worker-1  |    at Program.<Main>(String[] args)\n"
}
`

* PASS BT4 Analytics co binding

`json
[
  {
    "source": "edusubmit.submission.events",
    "vhost": "/",
    "destination": "edusubmit.analytics.submission-events",
    "destination_type": "queue",
    "routing_key": "submission.graded",
    "arguments": {},
    "properties_key": "submission.graded"
  },
  {
    "source": "edusubmit.submission.events",
    "vhost": "/",
    "destination": "edusubmit.analytics.submission-events",
    "destination_type": "queue",
    "routing_key": "submission.received",
    "arguments": {},
    "properties_key": "submission.received"
  },
  {
    "source": "edusubmit.submission.events",
    "vhost": "/",
    "destination": "edusubmit.notifications.submission-graded",
    "destination_type": "queue",
    "routing_key": "submission.graded",
    "arguments": {},
    "properties_key": "submission.graded"
  }
]
`

* PASS BT4 Analytics nhan su kien

`json
"analytics-worker-1  | [dtc235200025] Analytics.Worker dang nghe submission.received + submission.graded\nanalytics-worker-1  | [dtc235200025] [03:04:09] submission.received {\"SubmissionId\":2508,\"AssignmentId\":1,\"StudentId\":\"dtc235200025\",\"ReceivedAt\":\"2026-12-30T03:04:09.2232465+00:00\"}\nanalytics-worker-1  | [dtc235200025]     Thong ke: da nhan 1 bai, da cham 0 bai\nanalytics-worker-1  | [dtc235200025] [03:04:11] submission.graded {\"SubmissionId\":2508,\"AssignmentId\":1,\"StudentId\":\"dtc235200025\",\"Score\":8,\"Status\":\"Graded\",\"GradedAt\":\"2026-12-30T03:04:11.3035629+00:00\"}\nanalytics-worker-1  | [dtc235200025]     Thong ke: da nhan 1 bai, da cham 1 bai\n"
`
