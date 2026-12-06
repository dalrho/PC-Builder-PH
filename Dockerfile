FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PcBuilder.sln ./
COPY src/PcBuilder.Core/PcBuilder.Core.csproj src/PcBuilder.Core/
COPY src/PcBuilder.Data/PcBuilder.Data.csproj src/PcBuilder.Data/
COPY src/PcBuilder.Web/PcBuilder.Web.csproj src/PcBuilder.Web/
COPY tests/PcBuilder.Tests/PcBuilder.Tests.csproj tests/PcBuilder.Tests/
RUN dotnet restore PcBuilder.sln --disable-parallel -m:1

COPY . .
RUN dotnet publish src/PcBuilder.Web/PcBuilder.Web.csproj \
    --configuration Release \
    --no-restore \
    -m:1 \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000

ENTRYPOINT ["sh", "-c", "dotnet PcBuilder.Web.dll --urls http://0.0.0.0:${PORT:-10000}"]
