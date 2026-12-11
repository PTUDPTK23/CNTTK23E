using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

public sealed class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalcReply> Add(CalcRequest r, ServerCallContext c) => Reply(r.A + r.B);
    public override Task<CalcReply> Subtract(CalcRequest r, ServerCallContext c) => Reply(r.A - r.B);
    public override Task<CalcReply> Multiply(CalcRequest r, ServerCallContext c) => Reply(r.A * r.B);
    public override Task<CalcReply> Divide(CalcRequest r, ServerCallContext c)
    {
        if (r.B == 0) throw new RpcException(new Status(StatusCode.InvalidArgument, "Khong the chia cho 0."));
        return Reply(r.A / r.B);
    }
    public override Task<CalcReply> Sqrt(SqrtRequest r, ServerCallContext c)
    {
        if (r.Value < 0) throw new RpcException(new Status(StatusCode.InvalidArgument, "So am khong co can bac hai."));
        return Reply(Math.Sqrt(r.Value));
    }
    public override async Task MultiplicationTable(TableRequest r, IServerStreamWriter<TableRow> stream, ServerCallContext c)
    {
        if (r.Number is < 1 or > 9) throw new RpcException(new Status(StatusCode.InvalidArgument, "So phai tu 1 den 9."));
        var delay = Math.Clamp(r.DelayMs, 0, 5000);
        for (var i = 1; i <= 10; i++)
        {
            c.CancellationToken.ThrowIfCancellationRequested();
            await stream.WriteAsync(new TableRow { Step = i, Line = $"{r.Number} x {i} = {r.Number * i}" });
            if (delay > 0) await Task.Delay(delay, c.CancellationToken);
        }
    }
    public override async Task Countdown(CountdownRequest r, IServerStreamWriter<CountdownTick> stream, ServerCallContext c)
    {
        if (r.From is < 0 or > 100) throw new RpcException(new Status(StatusCode.InvalidArgument, "N phai tu 0 den 100."));
        var delay = Math.Clamp(r.DelayMs, 0, 5000);
        for (var n = r.From; n >= 0; n--)
        {
            c.CancellationToken.ThrowIfCancellationRequested();
            await stream.WriteAsync(new CountdownTick { Value = n });
            if (n > 0 && delay > 0) await Task.Delay(delay, c.CancellationToken);
        }
    }
    private static Task<CalcReply> Reply(double value) => Task.FromResult(new CalcReply { Result = value });
}
