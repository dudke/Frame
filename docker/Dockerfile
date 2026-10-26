FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY api/API.csproj api/
RUN dotnet restore api/API.csproj
COPY api/ api/
RUN dotnet publish api/API.csproj -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out/ ./
RUN mkdir -p /data && chown app:app /data
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
WORKDIR /data
ENTRYPOINT ["dotnet", "/app/API.dll", "--contentRoot", "/data"]
