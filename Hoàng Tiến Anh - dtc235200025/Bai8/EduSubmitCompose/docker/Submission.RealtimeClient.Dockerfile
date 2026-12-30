FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props .
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Submission.RealtimeClient/Submission.RealtimeClient.csproj Submission.RealtimeClient/
RUN dotnet restore Submission.RealtimeClient/Submission.RealtimeClient.csproj
COPY src/Submission.RealtimeClient/ Submission.RealtimeClient/
RUN dotnet publish Submission.RealtimeClient/Submission.RealtimeClient.csproj -c Release -o /app --no-restore /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Submission.RealtimeClient.dll"]
