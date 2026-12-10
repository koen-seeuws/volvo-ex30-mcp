# Volvo EX30 MCP Server

An [MCP](https://modelcontextprotocol.io/) server that exposes the [Volvo Cars APIs](https://developer.volvocars.com/apis/) as tools:

| API | What it covers |
| --- | --- |
| [Connected Vehicle API v2](https://developer.volvocars.com/apis/connected-vehicle/v2/overview/) | Vehicle details and status (doors, windows, tyres, warnings, diagnostics, odometer, statistics) and remote commands (lock, unlock, climatisation, honk/flash) |
| [Energy API v2](https://developer.volvocars.com/apis/energy/v2/overview/) | Battery charge level, electric range and charging state |
| [Energy Device API v1](https://developer.volvocars.com/apis/energy-device-api/v1/overview/) | Volvo wallbox control, charging sessions and RFID ID tokens |
| [Location API v1](https://developer.volvocars.com/apis/location/v1/overview/) | Last known location of the vehicle |

The server runs in one of two ways:

- **stdio** (the default): your MCP client starts the server on your machine. It acts for one Volvo ID user,
  configured with the settings below.
- **http**: you host the server, and everyone who connects signs in with their own Volvo ID and only reaches
  their own cars. See [Hosting the server for several users](#hosting-the-server-for-several-users).

## Configuration

Every Volvo API needs your application's **VCC API key** and a **Volvo ID access token** for the user
whose vehicle you query. Configure them with environment variables (or the equivalent `Volvo__*`
configuration keys, e.g. `Volvo__ApiKey`):

| Variable | Required | Description |
| --- | --- | --- |
| `VOLVO_API_KEY` | yes | Your application's VCC API key, from [your account](https://developer.volvocars.com/account/). |
| `VOLVO_ACCESS_TOKEN` | * | A Volvo ID access token. A [test access token](https://developer.volvocars.com/apis/docs/test-access-tokens/) works for trying things out, but expires after about an hour. |
| `VOLVO_CLIENT_ID` | * | OAuth2 client id of your published application. |
| `VOLVO_CLIENT_SECRET` | * | OAuth2 client secret of your published application. |
| `VOLVO_REFRESH_TOKEN` | * | A refresh token from the [authorisation code flow](https://developer.volvocars.com/apis/docs/authorisation/). |
| `VOLVO_VIN` | no | VIN used when a tool is called without one. Only needed with several cars: with one, the server finds it. |
| `VOLVO_WALLBOX_ID` | no | Wallbox EVSE ID (shown on the document Volvo provides with the wallbox) used when a wallbox tool is called without one. |
| `VOLVO_TOKEN_CACHE_PATH` | no | Where the rotated refresh token is stored. Defaults to `~/.volvo-ex30-mcp/tokens.json`; set it to an empty string to keep it in memory only. |
| `VOLVO_BASE_URL` | no | Base URL of the APIs. Defaults to `https://api.volvocars.com/`. |
| `VOLVO_TOKEN_ENDPOINT` | no | Volvo ID token endpoint. Defaults to `https://auth.volvocars.com/realms/volvocars/protocol/openid-connect/token`. |

\* Set either `VOLVO_ACCESS_TOKEN`, or `VOLVO_CLIENT_ID` + `VOLVO_CLIENT_SECRET` + `VOLVO_REFRESH_TOKEN`
(optionally together with an access token). With the refresh settings the server refreshes the access token
whenever it expires. Volvo ID rotates refresh tokens on every refresh, so the latest one is kept in the token
cache file; when you configure a new `VOLVO_REFRESH_TOKEN` it takes precedence over the cached one.

The access token must carry the scopes of the endpoints you use (for example `conve:doors_status`,
`energy:state:read` or `location:read`); each tool's description lists the scopes it needs.

### Volvo ID migration (deadline 31 January 2027)

Volvo ID is [moving to a new sign-in service](https://developer.volvocars.com/news/volvoid-migration/). OAuth clients
whose id starts with `dc-` stop working after 31 January 2027. This server already uses the new service
(`auth.volvocars.com`) and PKCE, so only your settings change:

1. On [your account](https://developer.volvocars.com/account/), create a new application. Its client id starts with
   `vid-dc-`, and it comes with a new VCC API key.
2. Set `VOLVO_CLIENT_ID`, `VOLVO_CLIENT_SECRET` and `VOLVO_API_KEY` to the new values. If you set
   `VOLVO_TOKEN_ENDPOINT` or `VOLVO_AUTHORIZATION_ENDPOINT` to a `volvoid.eu.volvocars.com` address, remove them.
3. Sign in again, as tokens from the old client do not work with the new one:
   - **stdio:** get a new refresh token with the new client (authorization code flow with PKCE) and set
     `VOLVO_REFRESH_TOKEN`. It replaces the one in the token cache.
   - **http:** nothing to do. When a user's old refresh token is refused, the server asks their MCP client to sign
     in again.
4. Once everything works, delete the old `dc-` application.

## Hosting the server for several users

With `VOLVO_TRANSPORT=http` the server listens for MCP's Streamable HTTP transport at `/mcp`. Nobody configures a
token: when an MCP client first connects, the user is asked to sign in with their own Volvo ID, and every tool call
afterwards uses that user's token.

### How the sign-in works

The server is the OAuth authorization server for MCP clients, and brokers the sign-in to Volvo ID:

1. The MCP client calls `/mcp` without a token and gets `401`, pointing it to the server's OAuth metadata.
2. The client registers itself and opens `/authorize` in the browser. The user sees a consent page naming the
   client, and approves it.
3. The server sends the user to Volvo ID with **your** application's client id, and Volvo ID sends them back to
   `/oauth/volvo/callback`.
4. The server stores the user's Volvo refresh token (encrypted) and gives the client its **own** tokens. MCP clients
   never see Volvo tokens.

When Volvo ID stops accepting a user's refresh token, the server revokes that user's tokens, so their client starts
a new sign-in on its own.

### Set up your Volvo application

On the [Volvo Cars developer portal](https://developer.volvocars.com/account/):

- Add `https://<your host>/oauth/volvo/callback` as a redirect URI.
- Enable the scopes the tools use, plus `openid`, which tells the server who signed in, and `email`, which lets you
  allow users by email address. The server asks for all of them by default; set `VOLVO_SCOPES` to ask for fewer.
- Other people can only sign in once Volvo has published your application. Until then, only your own Volvo ID works.

### Settings

| Variable | Required | Description |
| --- | --- | --- |
| `VOLVO_TRANSPORT` | yes | `http`. Also `--transport http` or `Volvo__Transport`. |
| `VOLVO_PUBLIC_URL` | yes | The URL people reach the server at, such as `https://volvo.example.com`. Serve it at the root of a domain, over HTTPS. |
| `VOLVO_API_KEY` | yes | Your application's VCC API key. |
| `VOLVO_CLIENT_ID`, `VOLVO_CLIENT_SECRET` | yes | Your application's OAuth2 credentials. |
| `VOLVO_ALLOWED_USERS` | * | Comma-separated Volvo ID user ids or email addresses that may sign in. |
| `VOLVO_ALLOW_ALL_USERS` | * | `true` lets every Volvo ID user sign in. They only reach their own cars, but use your API key's quota. |
| `VOLVO_DATA_PATH` | no | Folder for the database and the encryption keys. Defaults to `~/.volvo-ex30-mcp` (`/data` in the container). |
| `VOLVO_RATE_LIMIT_PER_MINUTE` | no | Most MCP requests per user per minute. Defaults to 60. |
| `VOLVO_SCOPES` | no | Space-separated scopes to ask for at sign-in. Must include `openid`; without `email`, only user ids work in `VOLVO_ALLOWED_USERS`. |
| `VOLVO_AUTHORIZATION_ENDPOINT` | no | Volvo ID authorization endpoint. Defaults to `https://auth.volvocars.com/realms/volvocars/protocol/openid-connect/auth`. |
| `ASPNETCORE_URLS` or `ASPNETCORE_HTTP_PORTS` | no | Where the server listens. The container listens on port 8080. |

\* With neither set, nobody can sign in. To allow yourself, sign in once: the page that refuses you shows your user
id. Add it to `VOLVO_ALLOWED_USERS` and restart.

`VOLVO_ACCESS_TOKEN`, `VOLVO_REFRESH_TOKEN`, `VOLVO_VIN` and `VOLVO_WALLBOX_ID` are ignored over http. A tool called
without a VIN uses the user's only car; with several, the user has to name one. Wallbox tools always need the EVSE ID.

### Run it with Docker

```bash
docker build -t volvo-ex30-mcp .
```

```bash
docker run -d --name volvo-ex30-mcp -p 127.0.0.1:8080:8080 -v volvo-ex30-mcp:/data -e VOLVO_PUBLIC_URL=https://volvo.example.com -e VOLVO_API_KEY=... -e VOLVO_CLIENT_ID=... -e VOLVO_CLIENT_SECRET=... -e VOLVO_ALLOWED_USERS=... volvo-ex30-mcp
```

Put a reverse proxy that terminates HTTPS in front of it (Caddy, nginx, Traefik or a cloud load balancer). `/healthz`
answers `ok` for health checks. Then add `https://volvo.example.com/mcp` to your MCP client as a remote server (in
Claude, as a custom connector); the client handles the sign-in.

### Things to know

- **Keep `/data` safe.** It holds the database and the keys that decrypt the stored Volvo refresh tokens; the keys are
  not encrypted at rest. Back it up: without the keys, everyone has to sign in again.
- **Run one instance.** Tokens are kept in a SQLite file and refreshes are coordinated in memory.
- **Every connection needs the user's approval.** Each client registers itself, so the consent page is the only
  thing standing between a link someone sends you and their client getting access to your car: read it before you
  continue.

## About this project

This project was created using the C# MCP server project template.

The MCP server is built as a self-contained application and does not require the .NET runtime to be installed on the target machine.
However, since it is self-contained, it must be built for each target platform separately.
By default, the template is configured to build for:
* `win-x64`
* `win-arm64`
* `osx-arm64`
* `linux-x64`
* `linux-arm64`
* `linux-musl-x64`

If your users require more platforms to be supported, update the list of runtime identifiers in the project's `<RuntimeIdentifiers />` element.

See [aka.ms/nuget/mcp/guide](https://aka.ms/nuget/mcp/guide) for the full guide.

## Checklist before publishing to NuGet.org

- Test the MCP server locally using the steps below.
- Update the package metadata in the .csproj file, in particular the `<PackageId>`.
- Update `.mcp/server.json` to declare your MCP server's inputs.
  - See [configuring inputs](https://aka.ms/nuget/mcp/guide/configuring-inputs) for more details.
- Pack the project using `dotnet pack`.

The `bin/Release` directory will contain the package file (.nupkg), which can be [published to NuGet.org](https://learn.microsoft.com/nuget/nuget-org/publish-a-package).

## Developing locally

To test this MCP server from source code (locally) without using a built MCP server package, you can configure your IDE to run the project directly using `dotnet run`.

```json
{
  "servers": {
    "Volvo.EX30.MCP": {
      "type": "stdio",
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "<PATH TO PROJECT DIRECTORY>"
      ],
      "env": {
        "VOLVO_API_KEY": "<your VCC API key>",
        "VOLVO_ACCESS_TOKEN": "<your access token>",
        "VOLVO_VIN": "<your VIN>"
      }
    }
  }
}
```

Refer to the VS Code or Visual Studio documentation for more information on configuring and using MCP servers:

- [Use MCP servers in VS Code](https://code.visualstudio.com/docs/copilot/chat/mcp-servers)
- [Use MCP servers in Visual Studio](https://learn.microsoft.com/visualstudio/ide/mcp-servers)

## Testing the MCP Server

Once configured, ask your MCP client something like `Is my car locked?` or `How much charge does my EX30 have?`. It should call the matching tool on the `Volvo.EX30.MCP` server and show you the results.

The unit tests in `tests/` need no Volvo account; run them with:

```bash
dotnet test Volvo.EX30.MCP.slnx
```

## Publishing to NuGet.org

1. Run `dotnet pack -c Release` to create the NuGet package
2. Publish to NuGet.org with `dotnet nuget push bin/Release/*.nupkg --api-key <your-api-key> --source https://api.nuget.org/v3/index.json`

## Using the MCP Server from NuGet.org

Once the MCP server package is published to NuGet.org, you can configure it in your preferred IDE. Both VS Code and Visual Studio use the `dnx` command to download and install the MCP server package from NuGet.org.

- **VS Code**: Create a `<WORKSPACE DIRECTORY>/.vscode/mcp.json` file
- **Visual Studio**: Create a `<SOLUTION DIRECTORY>\.mcp.json` file

For both VS Code and Visual Studio, the configuration file uses the following server definition:

```json
{
  "servers": {
    "Volvo.EX30.MCP": {
      "type": "stdio",
      "command": "dnx",
      "args": [
        "<your package ID here>",
        "--version",
        "<your package version here>",
        "--yes"
      ]
    }
  }
}
```

## More information

.NET MCP servers use the [ModelContextProtocol](https://www.nuget.org/packages/ModelContextProtocol) C# SDK. For more information about MCP:

- [Official Documentation](https://modelcontextprotocol.io/)
- [Protocol Specification](https://spec.modelcontextprotocol.io/)
- [GitHub Organization](https://github.com/modelcontextprotocol)
- [MCP C# SDK](https://csharp.sdk.modelcontextprotocol.io/)
