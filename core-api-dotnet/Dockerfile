FROM mcr.microsoft.com/dotnet/sdk:10.0.401@sha256:e70cdb7f80b0348f5cb85f19a8f670fca061f033d57eed12fa003d58b0e06317 AS build
WORKDIR /src

COPY core-api-dotnet/Directory.Packages.props core-api-dotnet/Directory.Packages.props
COPY core-api-dotnet/src/CoreBridge.Domain/CoreBridge.Domain.csproj core-api-dotnet/src/CoreBridge.Domain/
COPY core-api-dotnet/src/CoreBridge.Application/CoreBridge.Application.csproj core-api-dotnet/src/CoreBridge.Application/
COPY core-api-dotnet/src/CoreBridge.Infrastructure/CoreBridge.Infrastructure.csproj core-api-dotnet/src/CoreBridge.Infrastructure/
COPY core-api-dotnet/src/CoreBridge.Api/CoreBridge.Api.csproj core-api-dotnet/src/CoreBridge.Api/
RUN dotnet restore core-api-dotnet/src/CoreBridge.Api/CoreBridge.Api.csproj

COPY core-api-dotnet/src/ core-api-dotnet/src/
RUN dotnet publish core-api-dotnet/src/CoreBridge.Api/CoreBridge.Api.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.12@sha256:222759b391a1aaf241166672c8f99b2d4ada452e7b5319f3c6e8f265a37b5ad4 AS runtime
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "CoreBridge.Api.dll"]
