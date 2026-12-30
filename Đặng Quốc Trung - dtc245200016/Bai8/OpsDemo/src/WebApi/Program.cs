using System.Diagnostics;
using System.Net;
using System.Collections.Concurrent;
if (args.Contains("--health")) { using var p=new HttpClient{Timeout=TimeSpan.FromSeconds(3)}; try{return (await p.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode?0:1;}catch{return 1;} }
var builder=WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DEMO_"); builder.Configuration.AddCommandLine(args);
var backendUrl=builder.Configuration["BackendUrl"]??"http://localhost:5100"; var runMode=builder.Configuration["RunMode"]??"(khong co)";
builder.Services.AddHealthChecks(); builder.Services.AddHttpClient("Backend",c=>c.BaseAddress=new Uri(backendUrl));
var app=builder.Build(); app.Logger.LogInformation("{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",StudentInfo.Tag,runMode,backendUrl,Environment.MachineName);
app.MapHealthChecks("/health",new(){Predicate=_=>false}); app.MapHealthChecks("/health/ready");
app.MapGet("/",()=> $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/config",()=>Results.Ok(new{student=StudentInfo.Mssv,runMode,backendUrl,machine=Environment.MachineName}));
app.MapPost("/admin/fault", async (FaultRequest fault, IHttpClientFactory factory, CancellationToken ct) =>
{
    var client = factory.CreateClient("Backend");
    using var response = await client.PostAsJsonAsync("/admin/fault", fault, ct);
    var text = await response.Content.ReadAsStringAsync(ct);
    return Results.Content(text, "application/json", statusCode: (int)response.StatusCode);
});
async Task<(int Code,object? Body,long Ms)> CallBackend(string path,HttpMethod method,string? content,CancellationToken ct,string? key=null){var sw=Stopwatch.StartNew(); Exception? last=null; for(var attempt=1;attempt<=4;attempt++){try{using var msg=new HttpRequestMessage(method,path); if(content is not null)msg.Content=new StringContent(content,System.Text.Encoding.UTF8,"application/json"); if(key is not null)msg.Headers.Add("Idempotency-Key",key);using var client=app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("Backend");using var res=await client.SendAsync(msg,ct); if((int)res.StatusCode>=500 && attempt<4){app.Logger.LogWarning("{Tag} Thu lai lan {Attempt} sau {Ms} ms. Ly do: HTTP {Code}",StudentInfo.Tag,attempt,attempt*1000,(int)res.StatusCode);await Task.Delay(TimeSpan.FromSeconds(attempt),ct);continue;} var text=await res.Content.ReadAsStringAsync(ct);return((int)res.StatusCode,text,sw.ElapsedMilliseconds);}catch(Exception ex)when(ex is HttpRequestException or TaskCanceledException){last=ex;if(attempt<4){app.Logger.LogWarning("{Tag} Thu lai lan {Attempt} sau {Ms} ms. Ly do: {Reason}",StudentInfo.Tag,attempt,attempt*1000,ex.GetType().Name);await Task.Delay(TimeSpan.FromSeconds(attempt),ct);}}}return(503,last?.Message,sw.ElapsedMilliseconds);}
app.MapGet("/api/status",async(IHttpClientFactory f,CancellationToken ct)=>{var r=await CallBackend("/api/work",HttpMethod.Get,null,ct);return r.Code==200?Results.Ok(new{student=StudentInfo.Mssv,webapi=Environment.MachineName,elapsedMs=r.Ms,backend=r.Body}):Results.Problem("Backend khong tra loi",statusCode:503);});
var next=StudentInfo.IdBase; app.MapPost("/api/jobs",async(JobRequest req,HttpRequest h,CancellationToken ct)=>{var id=Interlocked.Increment(ref next);var key=h.Headers["Idempotency-Key"].ToString();var payload=System.Text.Json.JsonSerializer.Serialize(new BackendTask(id,req.Title));var r=await CallBackend("/api/tasks",HttpMethod.Post,payload,ct,key);return Results.Json(new{student=StudentInfo.Mssv,jobId=id,idempotencyKey=key,elapsedMs=r.Ms,backend=r.Body},statusCode:r.Code);});
app.Run();
return 0;
public record JobRequest(string Title); public record BackendTask(int JobId,string Title); public record FaultRequest(string Mode,int Count=1,int DelayMs=3000);
