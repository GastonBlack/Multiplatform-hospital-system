FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json .
COPY HospitalPlatform.Api/HospitalPlatform.Api.csproj HospitalPlatform.Api/
RUN dotnet restore HospitalPlatform.Api/HospitalPlatform.Api.csproj
COPY HospitalPlatform.Api/ HospitalPlatform.Api/
RUN dotnet publish HospitalPlatform.Api/HospitalPlatform.Api.csproj --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080 8443
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "HospitalPlatform.Api.dll"]
