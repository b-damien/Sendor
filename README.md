# SendorApi — Windows Service Setup

Guide to publish `Sendor.API` and run it as a background Windows Service (`SendorApi`) listening on `http://localhost:5180`.

## Prerequisites

- .NET SDK (`net10.0`)
- Windows machine with **Administrator** privileges (required for `sc.exe` service management)
- NuGet package `Microsoft.Extensions.Hosting.WindowsServices` (`10.0.16`) referenced in `Sendor.API.csproj`

## 1. Enable Windows Service Support in Code

In `Sendor.API/Program.cs`, register Windows Service hosting on the web application builder:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService();
```

Restore packages from the `Sendor.API` folder:

```powershell
cd Q:\Sendor\Sendor.API
dotnet restore
```

## 2. Publish `Sendor.API`

Publish **only** `Sendor.API.csproj` (avoid publishing the solution file directly so multi-target MAUI projects or sibling projects do not cause publish conflicts):

```powershell
cd Q:\Sendor\Sendor.API
dotnet publish .\Sendor.API.csproj -c Release -o "C:\Services\SendorApi"
```

Check the generated executable name inside `C:\Services\SendorApi` (typically `Sendor.API.exe` or `Sendor.Api.exe`).

## 3. Create, Start, and Verify the Windows Service

Open **PowerShell or Command Prompt as Administrator** and run:

```powershell
sc.exe create SendorApi binPath= '"C:\Services\SendorApi\Sendor.API.exe"' start= auto
sc.exe start SendorApi
sc.exe query SendorApi
```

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

## Notes

- **SQLite database (`sendor.db`):** `Program.cs` builds the database path using `Path.Combine(AppContext.BaseDirectory, "sendor.db")`. When running as a Windows Service from `C:\Services\SendorApi`, `sendor.db` lives in `C:\Services\SendorApi\sendor.db`.
- **Logs / errors:** If `sc.exe start SendorApi` fails or stops immediately, check Windows **Event Viewer** (`Windows Logs > Application`).


## View architecture 
```powershell
start .\architecture.html
```
