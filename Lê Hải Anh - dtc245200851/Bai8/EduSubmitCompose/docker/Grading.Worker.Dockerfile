FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Grading.Worker/Grading.Worker.csproj src/Grading.Worker/
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj src/EduSubmit.Contracts/
RUN dotnet restore src/Grading.Worker/Grading.Worker.csproj
COPY src/ src/
ENV DOTNET_PROCESSOR_COUNT=2
RUN dotnet publish src/Grading.Worker/Grading.Worker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Grading.Worker.dll"]
