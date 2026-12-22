FROM mcr.microsoft.com/dotnet/sdk:10.0.103 AS build
WORKDIR /work
COPY . .
ARG TARGET=Api
RUN dotnet restore --locked-mode && dotnet publish src/LedgerFlow.$TARGET --no-restore -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
RUN mkdir /keys && chown app:app /keys
USER $APP_UID
CMD ["dotnet","LedgerFlow.Api.dll"]
