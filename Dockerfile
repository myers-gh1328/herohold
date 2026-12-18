FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1
WORKDIR /src
COPY global.json LICENSE ./
COPY dotnet/ dotnet/
COPY starter/ starter/
RUN dotnet publish dotnet/Herohold.Web -c Release -o /publish \
    && test -x /publish/pdf-worker/Herohold.PdfWorker

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /publish/ ./
COPY --from=build /src/LICENSE ./LICENSE
COPY --from=build /src/starter/ /content/
ENV Herohold__DataDirectory=/state Herohold__RepositoryRoot=/content
RUN mkdir /state && chown "$APP_UID" /state
USER $APP_UID
ENTRYPOINT ["dotnet", "Herohold.Web.dll"]
