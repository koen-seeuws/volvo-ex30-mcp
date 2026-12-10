# Volvo EX30 MCP Server

An [MCP](https://modelcontextprotocol.io/) server that exposes the [Volvo Cars APIs](https://developer.volvocars.com/apis/) as tools:

| API | What it covers |
| --- | --- |
| [Connected Vehicle API v2](https://developer.volvocars.com/apis/connected-vehicle/v2/overview/) | Vehicle details and status (doors, windows, tyres, warnings, diagnostics, odometer, statistics) and remote commands (lock, unlock, climatisation, honk/flash) |
| [Energy API v2](https://developer.volvocars.com/apis/energy/v2/overview/) | Battery charge level, electric range and charging state |
| [Energy Device API v1](https://developer.volvocars.com/apis/energy-device-api/v1/overview/) | Volvo wallbox control, charging sessions and RFID ID tokens |
| [Location API v1](https://developer.volvocars.com/apis/location/v1/overview/) | Last known location of the vehicle |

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
| `VOLVO_VIN` | no | VIN used when a tool is called without one. Handy when you have a single car. |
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
