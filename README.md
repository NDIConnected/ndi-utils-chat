# CHAT over NDI

**Standard di metadati XML v1.0** per messaggistica testuale bidirezionale su flussi **NDI metadata**.

L’applicazione desktop in questo repository (**NDI Chat 1.2**) è una **reference implementation**: serve a dimostrare che lo standard funziona in rete reale, non è il prodotto finale. Qualsiasi altro software NDI può implementare lo stesso XML senza dipendere da questa app.

| Documento | Contenuto |
|-----------|-----------|
| **[CHAT-over-NDI-v1.0.md](CHAT-over-NDI-v1.0.md)** | Specifica completa (normativa) |
| **[CHAT-over-NDI-v1.0.pdf](CHAT-over-NDI-v1.0.pdf)** | Stessa specifica in PDF |
| **NdiChat.Core/** | Libreria .NET riusabile (serializzazione, filtri, dedup) |
| **NdiChatPoc/** | App WPF dimostrativa |

---

## Perché questo standard

In produzione broadcast servono spesso canali testuali leggeri tra postazioni (regia, replay, grafica, automation) che già usano **NDI** per video. Invece di aggiungere un protocollo parallelo, CHAT over NDI:

- riusa il **canale metadata** già presente in ogni sorgente NDI;
- resta **agnostico** rispetto al vendor (solo XML concordato);
- supporta **più partecipanti** e sessioni logiche distinte;
- lascia a ogni endpoint la scelta di UI (chat, log, overlay, automazione).

NDI trasporta byte; il significato “chat” è definito dal root `type="chat"`.

---

## Formato metadati (v1.0)

### Root

Ogni frame metadata NDI che porta CHAT contiene **un solo** elemento radice, **senza** prolog XML:

```xml
<ndi_metadata type="chat" version="1.0">
  <Session id="session_director_replay" scope="point_to_point">
    <Message>
      <MessageId>msg_1001</MessageId>
      <SenderId>director_room</SenderId>
      <MessageType>text</MessageType>
      <Text>Pronti su CAM 3?</Text>
      <Lang>it</Lang>
      <Format>plain</Format>
      <Priority>normal</Priority>
      <TimestampUtc>2025-12-06T10:15:30.123Z</TimestampUtc>
    </Message>
  </Session>
</ndi_metadata>
```

| Attributo / elemento | Ruolo |
|---------------------|--------|
| `ndi_metadata@type` | Deve essere `chat`. Altri `type` vanno ignorati. |
| `ndi_metadata@version` | Versione schema (oggi `1.0`). |
| `Session@id` | Identificatore conversazione (es. `session_control_room`). |
| `Session@scope` | `point_to_point`, `group`, `broadcast` (semantica consigliata). |
| `Message` | Un evento chat (testo, system, typing, ack, …). |

### Elementi messaggio (principali)

| Elemento | Obbligatorio | Descrizione |
|----------|--------------|-------------|
| `MessageId` | Consigliato | ID univoco nella sessione (dedup, thread, ack). |
| `SenderId` | Consigliato | Identità logica del partecipante (`director_room`, `replay_room`, …). |
| `MessageType` | Consigliato | `text`, `system`, `typing`, `ack`, … |
| `Text` | Per `text` | Contenuto UTF-8 (messaggi brevi). |
| `Lang` | Opzionale | BCP 47 (`it`, `en`, …). |
| `Format` | Opzionale | `plain`, `markdown`, `html`. |
| `Priority` | Opzionale | `low`, `normal`, `high`, `critical`. |
| `InReplyTo` | Opzionale | `MessageId` del messaggio a cui si risponde. |
| `TimestampUtc` | Consigliato | ISO 8601 UTC con suffisso `Z`. |
| `To` | Opzionale | Destinatario/i (`B` o `B,C`) per hint di routing. |

Messaggio diretto (unicast logico):

```xml
<Message>
  <MessageId>msg_2001</MessageId>
  <SenderId>A</SenderId>
  <MessageType>text</MessageType>
  <Text>@B pronti per il prossimo take?</Text>
  <To>B</To>
  <TimestampUtc>2025-12-06T11:30:00.000Z</TimestampUtc>
</Message>
```

Più messaggi nella stessa sessione possono stare nello **stesso frame** (batch). Più `Session` nello stesso frame sono ammesse per canali distinti.

Dettagli, pattern d’uso e estensibilità: **[CHAT-over-NDI-v1.0.md](CHAT-over-NDI-v1.0.md)**.

---

## Come viaggia su NDI

```mermaid
flowchart LR
  subgraph hub [Sorgente NDI Hub]
    S[NDI Sender]
    S -->|metadata downstream| R1[Receiver 1]
    S -->|metadata downstream| R2[Receiver 2]
    R1 -->|metadata upstream| S
    R2 -->|metadata upstream| S
  end
```

1. Un endpoint pubblica una **sorgente NDI** (tipicamente l’hub di produzione).
2. I client si **connettono come receiver** a quella sorgente.
3. I messaggi CHAT sono frame **metadata** (non video/audio):
   - **Downstream**: hub → tutti i receiver (broadcast del metadata).
   - **Upstream**: un receiver → hub (`SendMetadata` lato receiver), poi l’hub può **ribroadcastare** downstream.

Lo standard non impone un hub: due implementazioni possono scambiarsi metadata in altre topologie, ma il modello hub + ribroadcast è il più semplice per chat multi‑postazione.

---

## Logica della reference implementation (NDI Chat)

L’app dimostra tre concetti dello standard:

1. **Serializzazione XML** conforme (`NdiChat.Core` → `ChatMetadataSerializer`).
2. **Session + SenderId + To** per filtrare cosa mostrare in UI.
3. **Hub** che unisce downstream e upstream sullo stesso nome sorgente NDI.

### Ruoli nell’app

| Modalità | Ruolo NDI | Comportamento |
|--------|-----------|----------------|
| **Sender (Hub)** | Crea sorgente `NdiSourceName` | Invia metadata downstream; legge upstream; **ribroadcasta** ogni XML chat ricevuto. |
| **Receiver (Client)** | Si connette a sorgente esistente | Legge downstream; invia risposte **upstream** verso l’hub. |

### Flusso di un messaggio

```mermaid
sequenceDiagram
  participant C as Client Receiver
  participant H as Hub Sender
  participant C2 as Altro Client

  C->>H: metadata upstream (XML chat)
  H->>H: deserializza, valida Session
  H->>C: metadata downstream (ribroadcast)
  H->>C2: metadata downstream (ribroadcast)
```

Passi interni (semplificati):

1. L’utente scrive testo; opzionale `@nome` → elemento `<To>`.
2. Si costruisce `ChatSessionMetadata` con `scope` (`group` sull’hub, `point_to_point` se c’è `<To>`).
3. XML serializzato → `SendMetadata` (sender o receiver upstream).
4. I peer deserializzano; ignorano frame non `type="chat"`.
5. Filtro: stesso `Session.id` configurato in UI; rispetto di `<To>` (`NdiChat.Core.ChatMessageFilter`).
6. `MessageId` per deduplicazione se lo stesso frame arriva due volte.

Codice di riferimento:

- Hub: `NdiChatPoc/Services/NdiChatSenderHub.cs`
- Client: `NdiChatPoc/Services/NdiChatReceiverClient.cs`
- Modello / XML: `NdiChat.Core/`

### Cosa non fa la PoC (volutamente)

- Non definisce nuove API NDI: solo metadata esistenti.
- Non sostituisce intercom o IT chat enterprise.
- Non impone crittografia o autenticazione (estendibili fuori banda o in campi vendor).

---

## Implementare lo standard nel tuo prodotto

1. Leggere **[CHAT-over-NDI-v1.0.md](CHAT-over-NDI-v1.0.md)**.
2. All’invio: produrre XML con root `ndi_metadata type="chat"`.
3. Alla ricezione: parsare solo `type="chat"`; ignorare il resto.
4. Mappare `Session.id` alla vostra UI (stanza, canale produzione, …).
5. Usare `SenderId` / `To` per etichette e routing opzionale.
6. (Opzionale) riusare **NdiChat.Core** in .NET o tradurre serializer/filtri in altro linguaggio.

Compatibilità: includere `version="1.0"`; ignorare elementi sconosciuti; default sensati per campi mancanti (vedi spec §9 Evolution).

---

## Eseguire la demo (NDI Chat 1.2)

Requisiti: Windows x64, .NET 8, `Processing.NDI.Lib.x64.dll` in `native/` (vedi [native/README.md](native/README.md)).

```powershell
dotnet build NdiChat.sln -c Release
dotnet run --project NdiChatPoc\NdiChatPoc.csproj
```

**Prova rapida (2 istanze)**

1. **Hub** — tab Sender, Participant / NDI name `hub`, Session `session_poc_1` → **Start**.
2. **Client** — tab Receiver, Participant `client_A`, stessa Session → **Refresh** → sorgente `hub` → **Connect**.
3. Scrivi messaggi; `@client_A` per messaggio diretto.

Installer: `.\scripts\build-installer.ps1` → `NdiChatPoc\NDI-CHAT-Setup-1.2.exe`

---

## Repository

```
CHAT-over-NDI-v1.0.md    # Specifica
NdiChat.Core/            # Libreria
NdiChat.Core.Tests/      # Test unitari
NdiChatPoc/              # Demo WPF
scripts/                 # Publish / installer
native/                  # DLL NDI (non in git)
```

---

## Autore e licenza

**Roberto Musso** — dicembre 2025  

NDI® è marchio di Vizrt NDI AB.

Per domande o estensioni allo standard, aprire una issue su questo repository.
