FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/TicketFlashSale.API/TicketFlashSale.API.csproj src/TicketFlashSale.API/
COPY src/Shared/TicketFlashSale.Shared/TicketFlashSale.Shared.csproj src/Shared/TicketFlashSale.Shared/
COPY src/Modules/Identity/TicketFlashSale.Modules.Identity/TicketFlashSale.Modules.Identity.csproj src/Modules/Identity/TicketFlashSale.Modules.Identity/
COPY src/Modules/Events/TicketFlashSale.Modules.Events/TicketFlashSale.Modules.Events.csproj src/Modules/Events/TicketFlashSale.Modules.Events/
COPY src/Modules/Booking/TicketFlashSale.Modules.Booking/TicketFlashSale.Modules.Booking.csproj src/Modules/Booking/TicketFlashSale.Modules.Booking/
COPY src/Modules/Payments/TicketFlashSale.Modules.Payments/TicketFlashSale.Modules.Payments.csproj src/Modules/Payments/TicketFlashSale.Modules.Payments/

RUN dotnet restore src/TicketFlashSale.API/TicketFlashSale.API.csproj

COPY src/ src/
RUN dotnet publish src/TicketFlashSale.API/TicketFlashSale.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build --chown=app:app /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER app

HEALTHCHECK --interval=10s --timeout=3s --start-period=60s --retries=12 \
  CMD curl -fsS http://127.0.0.1:8080/healthz/live || exit 1

ENTRYPOINT ["dotnet", "TicketFlashSale.API.dll"]
