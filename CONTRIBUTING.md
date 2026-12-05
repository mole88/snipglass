# Building from source

Requires the .NET 10 SDK on Windows.

```
dotnet build
dotnet test
```

Release build:

```
dotnet publish src/TextSnap/TextSnap.csproj -p:PublishProfile=self-contained
```

Settings are stored in `%APPDATA%\TextSnap\settings.json`, logs in `%LOCALAPPDATA%\TextSnap\logs\`.

Issues and pull requests are welcome. For bugs, please include your Windows version, display scaling and monitor setup.
