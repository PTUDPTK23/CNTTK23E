FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY StudentInfo.cs ./
COPY BackendWorker/BackendWorker.csproj BackendWorker/
RUN dotnet restore BackendWorker/BackendWorker.csproj
COPY BackendWorker/ BackendWorker/
RUN dotnet publish BackendWorker/BackendWorker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=5100
EXPOSE 5100
COPY --from=build /app/publish ./
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=3 CMD ["dotnet", "BackendWorker.dll", "--health"]
ENTRYPOINT ["dotnet", "BackendWorker.dll"]
