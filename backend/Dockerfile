# https://hub.docker.com/_/microsoft-dotnet
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY TicketTracker.Api/TicketTracker.Api.csproj TicketTracker.Api/
RUN dotnet restore TicketTracker.Api/TicketTracker.Api.csproj

COPY TicketTracker.Api/ TicketTracker.Api/
RUN dotnet publish TicketTracker.Api/TicketTracker.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "TicketTracker.Api.dll"]
