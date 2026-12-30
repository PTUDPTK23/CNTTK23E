FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/ ./
RUN dotnet publish Submission.RealtimeClient/Submission.RealtimeClient.csproj -c Release -o /out --no-self-contained

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /out .

ENTRYPOINT ["dotnet", "Submission.RealtimeClient.dll"]
