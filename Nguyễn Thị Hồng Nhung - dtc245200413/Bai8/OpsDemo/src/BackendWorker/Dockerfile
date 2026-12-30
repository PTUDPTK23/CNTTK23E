FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/ ./
RUN dotnet publish BackendWorker/BackendWorker.csproj -c Release -o /out --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
HEALTHCHECK --interval=5s --timeout=5s --retries=10 CMD ["dotnet","BackendWorker.dll","--health"]
ENTRYPOINT ["dotnet", "BackendWorker.dll"]
