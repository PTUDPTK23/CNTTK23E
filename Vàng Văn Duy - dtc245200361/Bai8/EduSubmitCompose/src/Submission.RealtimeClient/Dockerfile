FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj src/EduSubmit.Contracts/
COPY src/Submission.RealtimeClient/Submission.RealtimeClient.csproj src/Submission.RealtimeClient/
RUN dotnet restore src/Submission.RealtimeClient/Submission.RealtimeClient.csproj
COPY src/EduSubmit.Contracts/ src/EduSubmit.Contracts/
COPY src/Submission.RealtimeClient/ src/Submission.RealtimeClient/
RUN dotnet publish src/Submission.RealtimeClient/Submission.RealtimeClient.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Submission.RealtimeClient.dll"]
