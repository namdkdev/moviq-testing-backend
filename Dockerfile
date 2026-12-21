FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /source
COPY global.json ./
COPY src/Seats.Api/Seats.Api.csproj src/Seats.Api/packages.lock.json src/Seats.Api/
RUN dotnet restore src/Seats.Api/Seats.Api.csproj --locked-mode
COPY src/Seats.Api/ src/Seats.Api/
RUN dotnet publish src/Seats.Api/Seats.Api.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
COPY --from=build --chown=app:app /app/publish ./
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Seats.Api.dll"]
