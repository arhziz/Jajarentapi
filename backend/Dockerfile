FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /src
COPY . .
RUN dotnet restore JajaRent.slnx --locked-mode
RUN dotnet publish src/JajaRent.Api/JajaRent.Api.csproj -c Release --no-restore -o /out /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS runtime
WORKDIR /app
COPY --from=build /out .
USER root
RUN mkdir -p /var/lib/jajarent/keys /var/lib/jajarent/pickup && chown -R app:app /var/lib/jajarent
USER app
ENV ASPNETCORE_HTTP_PORTS=8080 DataProtection__KeyPath=/var/lib/jajarent/keys
EXPOSE 8080
ENTRYPOINT ["dotnet", "JajaRent.Api.dll"]
