FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/GemeindeApp.Core/GemeindeApp.Core.csproj src/GemeindeApp.Core/
COPY src/GemeindeApp.Infrastructure/GemeindeApp.Infrastructure.csproj src/GemeindeApp.Infrastructure/
COPY src/GemeindeApp.Web/GemeindeApp.Web.csproj src/GemeindeApp.Web/

RUN dotnet restore src/GemeindeApp.Web/GemeindeApp.Web.csproj

COPY src/ src/
RUN dotnet publish src/GemeindeApp.Web/GemeindeApp.Web.csproj -c Release -o /app/publish /p:UseAppHost=false
RUN ls -la /app/publish/wwwroot/_framework/blazor.web*.js

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN mkdir -p /app/App_Data

ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV TZ=Europe/Berlin
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "GemeindeApp.Web.dll"]
