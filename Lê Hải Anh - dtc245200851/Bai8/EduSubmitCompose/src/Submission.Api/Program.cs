using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        var r = await probe.GetAsync("http://localhost:8080/health");
        Environment.ExitCode = r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        Environment.ExitCode = 1;
    }
    return;
}
var builder=WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHealthChecks();
var app=builder.Build();
app.MapHealthChecks("/health");
app.MapGet("/",()=>Results.Ok(new {service="Submission.Api",student=StudentInfo.Mssv,machine=Environment.MachineName,status="running"}));
app.MapPost("/api/submissions",async(SubmitAssignmentRequest request,SubmissionStore store,RabbitMqPublisher publisher,CancellationToken ct)=>
{
    if(request.AssignmentId<=0 || string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new {error="AssignmentId > 0, StudentId va AnswerText bat buoc"});
    var id=store.NextId();
    var job=new GradingJobMessage(id,request.AssignmentId,request.StudentId,request.AnswerText,DateTimeOffset.UtcNow);
    try { await publisher.Publish(job,ct); }
    catch(Exception ex) when (ex is RabbitMQ.Client.Exceptions.BrokerUnreachableException
        or RabbitMQ.Client.Exceptions.AlreadyClosedException or IOException or TimeoutException)
    {
        store.Fail(id);
        app.Logger.LogError(ex, "{Tag} Khong gui duoc bai {Id}",StudentInfo.Tag,id);
        return Results.Json(new {submissionId=id,studentId=request.StudentId,status="Failed",
            error="Khong gui duoc job den RabbitMQ"},statusCode:503);
    }
    store.Accept(id);
    app.Logger.LogInformation("{Tag} Nhan bai {Id}, da day job + submission.received",StudentInfo.Tag,id);
    return Results.Accepted($"/api/submissions/{id}",new SubmissionAcceptedResponse(id,"Processing",$"/api/submissions/{id}"));
});
app.MapGet("/api/submissions/{submissionId:int}",(int submissionId,SubmissionStore store)=>
    store.Get(submissionId) is {} status ? Results.Ok(new SubmissionStatusResponse(submissionId,status)):Results.NotFound());
app.Run();
public sealed class SubmissionStore
{
    private int _next=StudentInfo.SubmissionIdBase;
    private readonly ConcurrentDictionary<int,string> _statuses=new();
    public int NextId()=>Interlocked.Increment(ref _next);
    public void Fail(int id)=>_statuses[id]="Failed";
    public void Accept(int id)=>_statuses[id]="Processing";
    public string? Get(int id)=>_statuses.GetValueOrDefault(id);
}
public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    public async Task Publish(GradingJobMessage job,CancellationToken ct)
    {
        var factory=new ConnectionFactory {HostName=configuration["RabbitMq:HostName"]??Broker.Host,
            Port=configuration.GetValue<int?>("RabbitMq:Port")??Broker.Port,ClientProvidedName=$"Submission.Api-{StudentInfo.Mssv}"};
        await using var connection=await factory.CreateConnectionAsync(ct);
        await using var channel=await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled:true,publisherConfirmationTrackingEnabled:true),ct);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue,true,false,false,cancellationToken:ct);
        await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange,ExchangeType.Topic,true,false,cancellationToken:ct);
        var props=new BasicProperties {ContentType="application/json",Persistent=true,MessageId=job.SubmissionId.ToString(),Type=nameof(GradingJobMessage)};
        await channel.BasicPublishAsync("",MessagingNames.GradingQueue,true,props,JsonSerializer.SerializeToUtf8Bytes(job),ct);
        var evt=new SubmissionReceivedEvent(job.SubmissionId,job.AssignmentId,job.StudentId,job.SubmittedAt);
        props.Type=nameof(SubmissionReceivedEvent);
        await channel.BasicPublishAsync(MessagingNames.SubmissionEventsExchange,MessagingNames.SubmissionReceivedRoutingKey,false,props,JsonSerializer.SerializeToUtf8Bytes(evt),ct);
    }
}
