# Build-Kontext ist das Repo-Root: docker build -f src/backend/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Erst nur die Projektdateien kopieren, damit der Restore-Layer gecacht wird.
COPY Directory.Build.props ./
COPY src/backend/Domain/*.csproj src/backend/Domain/
COPY src/backend/Application/*.csproj src/backend/Application/
COPY src/backend/Infrastructure/*.csproj src/backend/Infrastructure/
COPY src/backend/Importers/*.csproj src/backend/Importers/
COPY src/backend/TaxEngine/*.csproj src/backend/TaxEngine/
COPY src/backend/Reports/*.csproj src/backend/Reports/
COPY src/backend/Api/*.csproj src/backend/Api/
RUN dotnet restore src/backend/Api/KryptoSteuer.Api.csproj --use-current-runtime -p:PublishReadyToRun=true

COPY src/backend/ src/backend/
# Vorübersetzt, damit nicht jeder Start den ganzen Code neu übersetzt.
RUN dotnet publish src/backend/Api/KryptoSteuer.Api.csproj -c Release -o /app --no-restore --use-current-runtime --self-contained false -p:PublishReadyToRun=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# curl für den Compose-Healthcheck; tesseract und pdftoppm (poppler-utils) lesen Fotos und Scans von Lohnbelegen
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl tesseract-ocr tesseract-ocr-deu poppler-utils \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Schlüsselring (Data Protection) und Zertifikat für den Rückweg von der Bank: Beide Volumes müssen für den unprivilegierten Benutzer beschreibbar sein.
RUN mkdir /keys /certs && chown $APP_UID /keys /certs
USER $APP_UID
ENTRYPOINT ["dotnet", "KryptoSteuer.Api.dll"]
