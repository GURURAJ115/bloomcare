# Multi-stage Dockerfile for Render Free Docker Web Service (.NET 8 + QuestPDF fonts)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY LeanPcos.Api.csproj ./
RUN dotnet restore LeanPcos.Api.csproj

COPY . ./
RUN dotnet publish LeanPcos.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Fonts & fontconfig required for crisp QuestPDF rendering on Linux
RUN apt-get update && apt-get install -y --no-install-recommends \
    libfontconfig1 \
    fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish ./

# Render injects $PORT (defaults to 8080 locally)
ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
EXPOSE 8080

CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} exec dotnet LeanPcos.Api.dll"]
