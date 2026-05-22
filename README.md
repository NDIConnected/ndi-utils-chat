# NDI Chat

Proof-of-concept for **CHAT over NDI** metadata (spec v1.0). Bidirectional text chat between NDI endpoints using XML metadata frames.

## Repository layout

| Path | Description |
|------|-------------|
| `CHAT-over-NDI-v1.0.md` | Metadata specification |
| `NdiChat.Core/` | Reusable library (models, XML, routing, history) |
| `NdiChat.Core.Tests/` | Unit tests |
| `NdiChatPoc/` | WPF desktop application (.NET 8) |
| `native/` | Place `Processing.NDI.Lib.x64.dll` here |
| `scripts/publish.ps1` | Release publish script |

## Prerequisites

- Windows 10/11 x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- NDI Runtime / SDK — copy `Processing.NDI.Lib.x64.dll` to `native/` (see `native/README.md`)

## Build and run

```powershell
cd "C:\path\to\NDI_CHAT"
dotnet build NdiChat.sln -c Release
dotnet test NdiChat.sln -c Release
dotnet run --project NdiChatPoc\NdiChatPoc.csproj
```

## Quick test (two instances)

1. **Instance A — Sender (Hub)**  
   Tab *Sender*, Participant `hub`, NDI source name `hub`, Session `session_poc_1` → **Start**.

2. **Instance B — Receiver (Client)**  
   Tab *Receiver*, Participant `client_A`, same Session → **Refresh** → select source `hub` → **Connect**.

3. Send messages from either side. Use `@client_A` in text for directed messages.

Default window size (~960×530) fits four instances on a 1920×1080 display (2×2).

## Publish installer (v1.2)

```powershell
.\scripts\build-installer.ps1
```

Output: `NdiChatPoc\NDI-CHAT-Setup-1.2.exe`

## Settings

Per-mode profiles: `%AppData%\NdiChatPoc\settings_sender.json`, `settings_receiver.json`  
Global: `%AppData%\NdiChatPoc\global.json` (window position, debug logging)  
Chat history: `%AppData%\NdiChatPoc\history\<session>.jsonl`

## Author

Roberto Musso — December 2025
