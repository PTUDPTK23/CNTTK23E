FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/BackendWorker/BackendWorker.csproj src/BackendWorker/
RUN dotnet restore src/BackendWorker/BackendWorker.csproj
COPY src/ src/
RUN dotnet publish src/BackendWorker/BackendWorker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=3 CMD ["dotnet", "BackendWorker.dll", "--health"]
ENTRYPOINT ["dotnet", "BackendWorker.dll"]
