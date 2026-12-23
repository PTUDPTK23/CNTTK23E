param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('api','noti','worker','client','analytics','order','user','all','orderhash','publish','dup','v2','pt1','pt3','pt4b')]
    [string]$TacVu
)
$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$edu = Join-Path $base 'EventDrivenNotificationSystem/src'
$pub = Join-Path $base 'PubSubDemo/src'
switch ($TacVu) {
    'api' { dotnet run --no-build --project "$edu/Submission.Api" --launch-profile http }
    'noti' { dotnet run --no-build --project "$edu/Notification.Api" --launch-profile http }
    'worker' { dotnet run --no-build --project "$edu/Grading.Worker" }
    'client' { dotnet run --no-build --project "$edu/Submission.RealtimeClient" }
    'analytics' { dotnet run --no-build --project "$edu/Analytics.Worker" }
    'order' { dotnet run --no-build --project "$pub/EventSubscriber" -- 'order.*' }
    'user' { dotnet run --no-build --project "$pub/EventSubscriber" -- 'user.*' }
    'all' { dotnet run --no-build --project "$pub/EventSubscriber" -- '#' }
    'orderhash' { dotnet run --no-build --project "$pub/EventSubscriber" -- 'order.#' }
    'publish' { dotnet run --no-build --project "$pub/EventPublisher" }
    'dup' { dotnet run --no-build --project "$pub/EventPublisher" -- dup }
    'v2' { dotnet run --no-build --project "$pub/EventPublisher" -- v2 }
    'pt1' { dotnet run --no-build --project "$pub/EventPublisher" -- order.created.v2 }
    'pt3' {
        # PT3: chi tien trinh nay phat routing key sai; khoi phuc khi thoat.
        $previous = $env:Grading__RoutingKey
        try {
            $env:Grading__RoutingKey = 'submission.grade'
            Write-Host 'PT3: routingKey = submission.grade (thieu d)'
            dotnet run --no-build --project "$edu/Grading.Worker"
        } finally { $env:Grading__RoutingKey = $previous }
    }
    'pt4b' {
        Write-Host 'PT4b: tat khoi kiem tra EventId trung lap'
        dotnet run --no-build --project "$pub/EventSubscriber" -- 'order.*' '--no-dedup'
    }
}
