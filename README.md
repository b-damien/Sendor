# SendorApi — Windows Service Setup

Guide to publish `Sendor.ApiService`, which hosts `Sendor.API`, and run it as a background Windows Service (`SendorApi`) listening on `http://localhost:5180`.

## Prerequisites

- .NET SDK (`net10.0`)
- Windows machine with **Administrator** privileges (required for `sc.exe` service management)
- NuGet package `Microsoft.Extensions.Hosting.WindowsServices` (`10.0.16`) referenced in `Sendor.ApiService.csproj`

## 1. How It Fits Together

- `Sendor.API`: the API itself (routes, SignalR, database).
- `Sendor.ApiService`: the Windows Service host. `ApiHostWorker` starts and stops the API.

Windows Service support is enabled in `Sendor.ApiService/Program.cs` with `AddWindowsService`.

## 2. Publish `Sendor.ApiService`

Publish **only** `Sendor.ApiService.csproj`, which includes `Sendor.API` (avoid publishing the solution file directly so multi-target MAUI projects or sibling projects do not cause publish conflicts):

```powershell
cd Q:\Sendor\Sendor.ApiService
dotnet publish .\Sendor.ApiService.csproj -c Release -o "C:\Services\SendorApi"
```

The service executable is `C:\Services\SendorApi\Sendor.ApiService.exe`.

## 3. Create, Start, and Verify the Windows Service

Open **PowerShell or Command Prompt as Administrator** and run:

```powershell
sc.exe create SendorApi binPath= '"C:\Services\SendorApi\Sendor.ApiService.exe"' start= auto
sc.exe start SendorApi
sc.exe query SendorApi
```

- If the service already exists and runs `Sendor.API.exe`, stop it, then point it to the new executable instead of creating it: `sc.exe config SendorApi binPath= '"C:\Services\SendorApi\Sendor.ApiService.exe"'`.
- `start= auto` configures the service to start automatically with Windows.
- `STATE : 4 RUNNING` in `sc.exe query SendorApi` confirms the service is active.

## 4. Update, Stop, or Remove the Service

Always stop the service before republishing binaries or deleting `sendor.db`:

```powershell
sc.exe stop SendorApi
```

After replacing files via `dotnet publish`:

```powershell
sc.exe start SendorApi
sc.exe query SendorApi
```

To delete the service:

```powershell
sc.exe stop SendorApi
sc.exe delete SendorApi
```

## Database Location

The SQLite database is here:

```text
C:\Services\SendorApi\sendor.db
```

- **Windows Service:** `sendor.db` is created next to the executable.
- **Development (`dotnet run`, Visual Studio):** the same file is used, through the `DbPath` setting in `Sendor.API/appsettings.Development.json`.
- **Backup:** stop the service first, then copy `sendor.db` along with `sendor.db-wal` and `sendor.db-shm` if they exist.

## Notes

- **Logs / errors:** If `sc.exe start SendorApi` fails or stops immediately, check Windows **Event Viewer** (`Windows Logs > Application`).


## View architecture 
```powershell
start .\architecture.html
```
