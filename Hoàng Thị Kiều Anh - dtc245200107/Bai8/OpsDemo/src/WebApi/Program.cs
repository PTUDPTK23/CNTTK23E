using System.Text.Json;
using System.Net.Http.Json;
if (args.Contains("--health")) { Console.WriteLine("Healthy dtc245200107 " + Environment.MachineName); return; }
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8080");
builder.Services.AddHttpClient("backend", c => c.BaseAddress = new Uri(builder.Configuration["BackendWorker:BaseUrl"] ?? "http://localhost:5100")).AddStandardResilienceHandler(o => { o.Retry.MaxRetryAttempts = 3; o.Retry.Delay = TimeSpan.FromMilliseconds(200); o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(8); });

var app = builder.Build();
app.MapGet("/api/status", async (IHttpClientFactory f, IConfiguration c) => { try { return Results.Ok(await f.CreateClient("backend").GetFromJsonAsync<object>("/api/status")); } catch (Exception e) { return Results.Json(new { student = Shared.StudentInfo.Mssv, error = e.Message }, statusCode: 503); } });
app.MapPost("/api/work", async (object body, IHttpClientFactory f, CancellationToken ct) => { var r = await f.CreateClient("backend").PostAsJsonAsync("/api/work", body, ct); return Results.Content(await r.Content.ReadAsStringAsync(ct), "application/json", statusCode: (int)r.StatusCode); });
app.MapGet("/api/tasks", async (IHttpClientFactory f, CancellationToken ct) => { var r = await f.CreateClient("backend").GetAsync("/api/tasks", ct); return Results.Content(await r.Content.ReadAsStringAsync(ct), "application/json", statusCode: (int)r.StatusCode); });
app.MapGet("/api/config", (IConfiguration c) => Results.Ok(new { student=Shared.StudentInfo.Mssv, demoValue=c["DEMO_Value"] ?? c["DEMO:Value"] ?? "unset", environment=app.Environment.EnvironmentName }));
app.MapGet("/health", () => Results.Ok(new { status="Healthy", student=Shared.StudentInfo.Mssv, machine=Environment.MachineName }));
app.MapGet("/health/ready", async (IHttpClientFactory f) => { try { using var r=await f.CreateClient("backend").GetAsync("/api/status"); return r.IsSuccessStatusCode ? Results.Ok(new {status="Ready"}) : Results.StatusCode(503); } catch { return Results.StatusCode(503); } });
app.MapPost("/api/jobs", async (HttpRequest req, IHttpClientFactory f, CancellationToken ct) => { using var msg=new HttpRequestMessage(HttpMethod.Post,"/api/jobs") { Content=JsonContent.Create(await JsonDocument.ParseAsync(req.Body,cancellationToken:ct)) }; if(req.Headers.TryGetValue("Idempotency-Key",out var key)) msg.Headers.TryAddWithoutValidation("Idempotency-Key",key.ToString()); try { var r=await f.CreateClient("backend").SendAsync(msg,ct); return Results.Content(await r.Content.ReadAsStringAsync(ct),"application/json",statusCode:(int)r.StatusCode); } catch { return Results.StatusCode(503); } });
app.Run();



