FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj src/EduSubmit.Contracts/
COPY src/Analytics.Worker/Analytics.Worker.csproj src/Analytics.Worker/
RUN dotnet restore src/Analytics.Worker/Analytics.Worker.csproj
COPY src/EduSubmit.Contracts/ src/EduSubmit.Contracts/
COPY src/Analytics.Worker/ src/Analytics.Worker/
RUN dotnet publish src/Analytics.Worker/Analytics.Worker.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Analytics.Worker.dll"]
