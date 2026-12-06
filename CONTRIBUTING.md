# Building from source

Requires the .NET 10 SDK on Windows.

```powershell
dotnet build Snipglass.slnx
dotnet test Snipglass.slnx
```

Release publish:

```powershell
dotnet publish src/Snipglass/Snipglass.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
```

Installer & portable packages:

```powershell
dotnet tool restore
pwsh tools/build-release.ps1 -Version 1.0.0
```

In Windows PowerShell, run `powershell -ExecutionPolicy Bypass -File tools/build-release.ps1 -Version 1.0.0`.

Settings are stored in `%APPDATA%\Snipglass\settings.json`, logs in `%LOCALAPPDATA%\Snipglass\logs\`.

Issues and pull requests are welcome. For bugs, please include your Windows version, display scaling and monitor setup.
