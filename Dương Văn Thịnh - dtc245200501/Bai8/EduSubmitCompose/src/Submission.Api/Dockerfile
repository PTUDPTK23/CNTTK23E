FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj src/EduSubmit.Contracts/
COPY src/Submission.Api/Submission.Api.csproj src/Submission.Api/
RUN dotnet restore src/Submission.Api/Submission.Api.csproj
COPY src/ src/
RUN dotnet publish src/Submission.Api/Submission.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish ./
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=3 CMD ["dotnet", "Submission.Api.dll", "--health"]
ENTRYPOINT ["dotnet", "Submission.Api.dll"]
