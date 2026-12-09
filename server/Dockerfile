# API TastyHUB (.NET 10). Contextul de build este radacina repo-ului (are nevoie de seed/).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY server/Directory.Build.props server/TastyHub.slnx ./
COPY server/src/TastyHub.Domain/TastyHub.Domain.csproj src/TastyHub.Domain/
COPY server/src/TastyHub.Application/TastyHub.Application.csproj src/TastyHub.Application/
COPY server/src/TastyHub.Infrastructure/TastyHub.Infrastructure.csproj src/TastyHub.Infrastructure/
COPY server/src/TastyHub.Api/TastyHub.Api.csproj src/TastyHub.Api/
RUN dotnet restore src/TastyHub.Api/TastyHub.Api.csproj
COPY server/src/ src/
RUN dotnet publish src/TastyHub.Api/TastyHub.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN mkdir -p /data/images /data/mail && chown -R app:app /data
COPY --from=build /app/publish .
COPY seed/ /app/seed/
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Seed__Path=/app/seed \
    Images__Path=/data/images \
    Smtp__DevOutbox=/data/mail
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "TastyHub.Api.dll"]
