# 云发布基础运行时镜像，可由构建参数覆盖；仅换镜像不会自动更改应用目标框架。
ARG FRAME_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0

# 云发布复用服务器已有运行时镜像；清理旧程序后平铺复制，避免携带旧应用文件和历史镜像层。
FROM ${FRAME_RUNTIME_IMAGE} AS cloud-base
USER root
RUN rm -rf /app /data && mkdir -p /app /data && chown 1654:1654 /data

FROM scratch AS cloud-runtime
COPY --from=cloud-base / /
COPY publish/ /app/
ENV DOTNET_ROOT=/usr/share/dotnet DOTNET_RUNNING_IN_CONTAINER=true ASPNETCORE_HTTP_PORTS=8080
# 云容器使用固定非 root 身份，与宿主机持久目录所有者保持一致。
USER 1654:1654
# 运行时内容根目录；挂载 appsettings.json、storage 和日志等持久数据。
WORKDIR /data
# 声明容器内监听端口，不代表向公网开放；是否开放由 Compose/Nginx 配置决定。
EXPOSE 8080
ENTRYPOINT ["dotnet", "/app/API.dll", "--contentRoot", "/data"]

# 最后的 runtime 是本机 Docker 默认构建目标；云发布显式选择 cloud-runtime。
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY docker/Directory.Build.props docker/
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
# 本机运行阶段使用 ASP.NET 镜像内置非 root 用户。
USER app
WORKDIR /data
ENTRYPOINT ["dotnet", "/app/API.dll", "--contentRoot", "/data"]
