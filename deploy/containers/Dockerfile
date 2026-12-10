# WP-00 / OPS-01: build-only template; không chạy migration, app hoặc test trong build.
# Release image phải khóa digest và có scan/provenance trước activation theo G7.
FROM mcr.microsoft.com/dotnet/sdk:10.0.401 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/backend/ ./src/backend/
RUN dotnet restore src/backend/Erp.slnx --locked-mode
RUN dotnet publish src/backend/Erp.Api/Erp.Api.csproj -c Release --no-restore -p:UseAppHost=false -o /app/api
RUN dotnet publish src/backend/Erp.Worker/Erp.Worker.csproj -c Release --no-restore -p:UseAppHost=false -o /app/worker

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS api
WORKDIR /app
COPY --from=build /app/api/ ./
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Erp.Api.dll"]

FROM mcr.microsoft.com/dotnet/runtime:10.0.15 AS worker
WORKDIR /app
COPY --from=build /app/worker/ ./
USER $APP_UID
ENTRYPOINT ["dotnet", "Erp.Worker.dll"]
