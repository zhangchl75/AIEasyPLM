# ==================== 后端 ====================
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# 还原依赖
COPY backend/AieasyPlm.Api/*.csproj          AieasyPlm.Api/
COPY backend/AieasyPlm.Domain/*.csproj       AieasyPlm.Domain/
COPY backend/AieasyPlm.Infrastructure/*.csproj AieasyPlm.Infrastructure/
COPY backend/AieasyPlm.Repository/*.csproj   AieasyPlm.Repository/
COPY backend/AieasyPlm.Service/*.csproj      AieasyPlm.Service/
RUN dotnet restore AieasyPlm.Api/AieasyPlm.Api.csproj

# 编译
COPY backend/ .
RUN dotnet publish AieasyPlm.Api/AieasyPlm.Api.csproj -c Release -o /app

# 运行
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:5000
EXPOSE 5000
ENTRYPOINT ["dotnet", "AieasyPlm.Api.dll"]
