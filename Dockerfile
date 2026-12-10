# The http transport: a hosted server where every user signs in with their own Volvo ID.
# Build:  docker build -t volvo-ex30-mcp .
# Run:    see "Hosting the server for several users" in README.md.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

RUN case "$TARGETARCH" in arm64) echo linux-arm64 ;; *) echo linux-x64 ;; esac > /tmp/rid

COPY Volvo.EX30.MCP.csproj ./
RUN dotnet restore Volvo.EX30.MCP.csproj -r "$(cat /tmp/rid)"

COPY . .
RUN dotnet publish Volvo.EX30.MCP.csproj -c Release -r "$(cat /tmp/rid)" --no-restore -o /app

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0
WORKDIR /app
COPY --from=build /app/Volvo.EX30.MCP ./

# The database and the data protection keys live in /data: keep it on a volume and back it up.
RUN mkdir /data && chown "$APP_UID" /data
VOLUME /data

ENV VOLVO_TRANSPORT=http \
    VOLVO_DATA_PATH=/data \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["./Volvo.EX30.MCP"]
