# The Web app as a read-only demo over made-up chats (docs/Architecture.md, "Demo mode").
#   docker build -t multimessengeranalytics-demo .
#   docker run --rm -p 8080:8080 --memory 1g multimessengeranalytics-demo

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Web/Web.csproj --configuration Release --output /app
# Made here and not copied in: a folder made on Windows keeps its key where only that Windows account reads it.
# The key that signs the tokens does not go into an image anyone may pull: each container makes its own.
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet run --project tests/DemoExport --configuration Release -- --data /demo-data \
    && rm /demo-data/jwt.key

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
COPY LICENSE THIRD-PARTY-NOTICES.md ./
# The app's own user owns the folder: LiteDB opens its files for writing even to read them.
COPY --from=build --chown=$APP_UID:$APP_UID /demo-data /demo-data

# The platform in front ends TLS; without the forwarded scheme the app would take every visitor's connection for an
# insecure one: no HSTS, and a warning in the log. The app answers to its own computer's names alone; a demo holds nothing
# to protect and answers to whatever name it is given.
ENV Demo__Enabled=true \
    AllowedHosts=* \
    Storage__RootDirectory=/demo-data \
    ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MultiMessengerAnalytics.Web.dll"]
