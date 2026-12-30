FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props QuanLyThi_ASET.sln ./
COPY QuanLyThi_ASET.Domain/QuanLyThi_ASET.Domain.csproj QuanLyThi_ASET.Domain/
COPY QuanLyThi_ASET.Application/QuanLyThi_ASET.Application.csproj QuanLyThi_ASET.Application/
COPY QuanLyThi_ASET.Infrastructure/QuanLyThi_ASET.Infrastructure.csproj QuanLyThi_ASET.Infrastructure/
COPY QuanLyThi_ASET.Web/QuanLyThi_ASET.Web.csproj QuanLyThi_ASET.Web/
RUN dotnet restore QuanLyThi_ASET.Web/QuanLyThi_ASET.Web.csproj

COPY QuanLyThi_ASET.Domain/ QuanLyThi_ASET.Domain/
COPY QuanLyThi_ASET.Application/ QuanLyThi_ASET.Application/
COPY QuanLyThi_ASET.Infrastructure/ QuanLyThi_ASET.Infrastructure/
COPY QuanLyThi_ASET.Web/ QuanLyThi_ASET.Web/
RUN dotnet publish QuanLyThi_ASET.Web/QuanLyThi_ASET.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_NOLOGO=true
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "QuanLyThi_ASET.Web.dll"]
