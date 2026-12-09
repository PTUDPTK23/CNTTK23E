using Grpc.Core;
using CalcGrpc;

namespace CalcGrpcService.Services;

public class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalcResponse> Add(CalcRequest request, ServerCallContext context)
    {
        return Task.FromResult(new CalcResponse
        {
            Result = request.Num1 + request.Num2
        });
    }

    public override async Task StreamSqrt(SqrtRequest request, IServerStreamWriter<SqrtResponse> responseStream, ServerCallContext context)
    {
        for (int i = 1; i <= 5; i++)
        {
            if (context.CancellationToken.IsCancellationRequested) break;
            await responseStream.WriteAsync(new SqrtResponse { Result = Math.Sqrt(request.Number) * i });
            await Task.Delay(500);
        }
    }
}