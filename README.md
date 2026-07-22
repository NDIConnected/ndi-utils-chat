# CHAT over NDI

> **Sample / reference software.** NDI Chat is an MIT-licensed community sample, **not officially supported** as a production product. Chat messages travel over **NDI metadata** with **no authentication**. See [SECURITY.md](SECURITY.md) before deploying on shared networks.

**XML metadata standard v1.0** for bidirectional text messaging over **NDI metadata** streams.

**Version:** 1.2  
**Platform:** Windows 10/11 x64  
**.NET:** 8.0  
**Status:** Sample / R&D release  
**Repository:** [NDIConnected/ndi-utils-chat](https://github.com/NDIConnected/ndi-utils-chat)

The desktop app in this repository (**NDI Chat**) is a **reference implementation**: it proves the standard works on a real network; it is not the final product. Any NDI-capable software can implement the same XML without depending on this app.

| Document | Contents |
|----------|----------|
| **[CHAT-over-NDI-v1.0.md](CHAT-over-NDI-v1.0.md)** | Full normative specification |
| **[CHAT-over-NDI-v1.0.pdf](CHAT-over-NDI-v1.0.pdf)** | Same specification (PDF) |
| **NdiChat.Core/** | Reusable .NET library (serialization, filters, dedup) |
| **NDI-Chat/** | Reference desktop application (WPF) |

---

## Why this standard

Broadcast production often needs lightweight text channels between stations (director, replay, graphics, automation) that already use **NDI** for video. Instead of adding a parallel protocol, CHAT over NDI:

- reuses the **metadata channel** already present on every NDI source;
- stays **vendor-agnostic** (agreed XML only);
- supports **multiple participants** and logical sessions;
- leaves UI choices to each endpoint (chat, log, overlay, automation).

NDI carries bytes; the “chat” meaning is defined by the root `type="chat"`.

---

## Metadata format (v1.0)

### Root

Each NDI metadata frame carrying CHAT contains **one** root element, **without** an XML prolog:

```xml
<ndi_metadata type="chat" version="1.0">
  <Session id="session_director_replay" scope="point_to_point">
    <Message>
      <MessageId>msg_1001</MessageId>
      <SenderId>director_room</SenderId>
      <MessageType>text</MessageType>
      <Text>Ready on CAM 3?</Text>
      <Lang>en</Lang>
      <Format>plain</Format>
      <Priority>normal</Priority>
      <TimestampUtc>2025-12-06T10:15:30.123Z</TimestampUtc>
    </Message>
  </Session>
</ndi_metadata>
```

| Attribute / element | Role |
|---------------------|------|
| `ndi_metadata@type` | Must be `chat`. Other `type` values are ignored. |
| `ndi_metadata@version` | Schema version (currently `1.0`). |
| `Session@id` | Conversation identifier (e.g. `session_control_room`). |
| `Session@scope` | `point_to_point`, `group`, `broadcast` (recommended semantics). |
| `Message` | One chat event (text, system, typing, ack, …). |

### Message elements (main)

| Element | Required | Description |
|---------|----------|-------------|
| `MessageId` | Recommended | Unique ID in the session (dedup, threads, ack). |
| `SenderId` | Recommended | Logical participant (`director_room`, `replay_room`, …). |
| `MessageType` | Recommended | `text`, `system`, `typing`, `ack`, … |
| `Text` | For `text` | UTF-8 content (short messages). |
| `Lang` | Optional | BCP 47 (`en`, `it`, …). |
| `Format` | Optional | `plain`, `markdown`, `html`. |
| `Priority` | Optional | `low`, `normal`, `high`, `critical`. |
| `InReplyTo` | Optional | `MessageId` of the message being replied to. |
| `TimestampUtc` | Recommended | ISO 8601 UTC with `Z` suffix. |
| `To` | Optional | Recipient(s) (`B` or `B,C`) for routing hints. |

Directed message (logical unicast):

```xml
<Message>
  <MessageId>msg_2001</MessageId>
  <SenderId>A</SenderId>
  <MessageType>text</MessageType>
  <Text>@B ready for the next take?</Text>
  <To>B</To>
  <TimestampUtc>2025-12-06T11:30:00.000Z</TimestampUtc>
</Message>
```

Multiple messages in the same session may share **one frame** (batch). Multiple `Session` elements in one frame are allowed for distinct channels.

Details, usage patterns, and extensibility: **[CHAT-over-NDI-v1.0.md](CHAT-over-NDI-v1.0.md)**.

---

## How it travels on NDI

```mermaid
flowchart LR
  subgraph hub [NDI Hub Source]
    S[NDI Sender]
    S -->|metadata downstream| R1[Receiver 1]
    S -->|metadata downstream| R2[Receiver 2]
    R1 -->|metadata upstream| S
    R2 -->|metadata upstream| S
  end
```

1. An endpoint publishes an **NDI source** (typically the production hub).
2. Clients **connect as receivers** to that source.
3. CHAT messages are **metadata** frames (not video/audio):
   - **Downstream**: hub → all receivers (metadata broadcast).
   - **Upstream**: receiver → hub (`SendMetadata` on the receiver), then the hub may **rebroadcast** downstream.

The standard does not require a hub: two implementations can exchange metadata in other topologies, but hub + rebroadcast is the simplest multi-station chat model.

---

## Reference implementation logic (NDI Chat)

The app demonstrates three standard concepts:

1. **Conformant XML serialization** (`NdiChat.Core` → `ChatMetadataSerializer`).
2. **Session + SenderId + To** to filter what the UI shows.
3. **Hub** that merges downstream and upstream on the same NDI source name.

### Roles in the app

| Mode | NDI role | Behavior |
|------|----------|----------|
| **Sender (Hub)** | Creates source `NdiSourceName` | Sends metadata downstream; reads upstream; **rebroadcasts** every chat XML received. |
| **Receiver (Client)** | Connects to an existing source | Reads downstream; sends **upstream** replies to the hub. |

### Message flow

```mermaid
sequenceDiagram
  participant C as Client Receiver
  participant H as Hub Sender
  participant C2 as Other Client

  C->>H: metadata upstream (chat XML)
  H->>H: deserialize, validate Session
  H->>C: metadata downstream (rebroadcast)
  H->>C2: metadata downstream (rebroadcast)
```

Internal steps (simplified):

1. User types text; optional `@name` → `<To>` element.
2. Build `ChatSessionMetadata` with `scope` (`group` on hub, `point_to_point` when `<To>` is set).
3. Serialize XML → `SendMetadata` (sender or receiver upstream).
4. Peers deserialize; ignore frames that are not `type="chat"`.
5. Filter: same `Session.id` as configured in the UI; honor `<To>` (`NdiChat.Core.ChatMessageFilter`).
6. `MessageId` for deduplication when the same frame arrives twice.

Reference code:

- Hub: `NDI-Chat/Services/NdiChatSenderHub.cs`
- Client: `NDI-Chat/Services/NdiChatReceiverClient.cs`
- Model / XML: `NdiChat.Core/`

### NDI SDK 6.3 (Discovery Server, advertiser, receiver commands)

The demo optionally uses **NDI 6** APIs (`Processing.NDI.SendAdvertiser.h`, `RecvAdvertiser.h`, `RecvListener.h`), in addition to classic mDNS / finder discovery:

| API | Role in NDI Chat |
|-----|------------------|
| **Send Advertiser** | Registers the hub sender on the **NDI Discovery Server** with `allow_monitoring` (monitoring only; does not replace mDNS). |
| **Recv Advertiser** | Advertises the client receiver on the Discovery Server; with `allow_controlling=true` accepts **remote commands** (e.g. connect). |
| **Recv Listener** | On the hub: lists advertised receivers and calls `NDIlib_recv_listener_send_connect` to point a client at the hub source. |

Requirements:

- `Processing.NDI.Lib.x64.dll` **6.x** in `native/` (e.g. from `C:\Program Files\NDI\NDI 6 SDK\Bin\x64\`).
- **NDI Discovery Server** running (URL in UI, e.g. `127.0.0.1:5959`).
- Interop: `NDI-Chat/Services/NdiInterop.Ndi6.cs`, `Ndi6DiscoveryService.cs`.

The NDI source remains discoverable as before; 6.x advertiser APIs add Discovery Server visibility and control; they do not replace the finder for the local source list.

### Out of scope for the reference app (by design)

- Does not define new NDI APIs—only existing metadata.
- Does not replace intercom or enterprise IT chat.
- Does not mandate encryption or authentication (can be extended out of band or in vendor fields).

---

## Implementing the standard in your product

1. Read **[CHAT-over-NDI-v1.0.md](CHAT-over-NDI-v1.0.md)**.
2. On send: produce XML with root `ndi_metadata type="chat"`.
3. On receive: parse only `type="chat"`; ignore the rest.
4. Map `Session.id` to your UI (room, production channel, …).
5. Use `SenderId` / `To` for labels and optional routing.
6. (Optional) reuse **NdiChat.Core** in .NET or port serializer/filters to another language.

Compatibility: include `version="1.0"`; ignore unknown elements; sensible defaults for missing fields (see spec §9 Evolution).

---

## Running the demo

Requirements: Windows x64, .NET 8, `Processing.NDI.Lib.x64.dll` in `native/` (see [native/README.md](native/README.md)).

```powershell
dotnet build NdiChat.sln -c Release
dotnet run --project NDI-Chat\NDI-Chat.csproj
```

**Quick test (two instances)**

1. **Hub** — Sender tab, Participant / NDI name `hub`, Session `session_demo_1` → **Start**.
2. **Client** — Receiver tab, Participant `client_A`, same Session → **Refresh** → source `hub` → **Connect**.
3. Send messages; use `@client_A` for a directed message.

**Installer** (includes the NDI runtime DLL next to the app):

```powershell
.\scripts\build-installer.ps1
```

Output: `NDI-Chat\NDI-CHAT-Setup-<version>.exe` (version from `NDI-Chat/installer.iss`) — ships `Processing.NDI.Lib.x64.dll` from `native/` (NDI SDK license applies; see NDI SDK documentation).

---

## Repository layout

```
ndi-utils-chat/               # Repository root (standard + reference app)
├── CHAT-over-NDI-v1.0.md     # Normative metadata specification
├── NdiChat.Core/             # Shared .NET library
├── NdiChat.Core.Tests/       # Unit tests
├── NDI-Chat/                 # Reference desktop app (hub + client UI)
│   ├── installer.iss         # Windows installer (Inno Setup)
│   └── publish_win_x64/      # Publish output (generated, gitignored)
├── scripts/                  # publish.ps1, build-installer.ps1
├── Licenses/                 # MIT + third-party + NDI SDK notices
└── native/                   # NDI SDK DLL (local only, not in git)
```

Open `NdiChat.sln` in Visual Studio to build the full solution.

---

## Documentation

| Doc | Purpose |
|-----|---------|
| [SECURITY.md](SECURITY.md) | Sample notice, NDI network trust model, vulnerability reporting |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Build, PRs, issue reporting |
| [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) | Contributor Covenant |
| [CHANGELOG.md](CHANGELOG.md) | Release history |

---

## License

MIT License — Copyright (c) 2026 Vizrt NDI AB. See [LICENSE](LICENSE) (also in `Licenses/LICENSE`).

Third-party components are listed in [THIRD-PARTY-LICENSES.txt](THIRD-PARTY-LICENSES.txt). When redistributing the NDI runtime DLL, also include [Processing.NDI.Lib.Licenses.txt](Processing.NDI.Lib.Licenses.txt) (NDI SDK third-party notices). The NDI logo and NDI® trademark are **not** covered by MIT; see those files for redistribution and trademark notes.

Contributing: [CONTRIBUTING.md](CONTRIBUTING.md). Code of conduct: [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md). Security: [SECURITY.md](SECURITY.md).

For questions or standard extensions, open an issue on [NDIConnected/ndi-utils-chat](https://github.com/NDIConnected/ndi-utils-chat).
