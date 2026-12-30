FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj EduSubmit.Contracts/
COPY src/Submission.Api/Submission.Api.csproj Submission.Api/
RUN dotnet restore Submission.Api/Submission.Api.csproj
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Submission.Api/ Submission.Api/
RUN dotnet publish Submission.Api/Submission.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
HEALTHCHECK --interval=5s --timeout=5s CMD ["dotnet", "Submission.Api.dll", "--health"]
ENTRYPOINT ["dotnet", "Submission.Api.dll"]
