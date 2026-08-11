# SupportDashboard

A simple C# .Net Application to monitor different metrics on the current system.

## How to build

Enter in Terminal:

```bash
# To build the project
dotnet build

# To create the executable
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

After that you should find your Executable at `./bin/Release/net10.0/x64/SupportDashboard.exe` or equivalent if you're using a different .Net version.
