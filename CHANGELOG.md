# Changelog

All notable changes to NDI Chat / CHAT over NDI are documented here.

Format based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [1.3.1] — 2026-12

### Added
- "Clear chat" button in the title bar: after confirmation, removes the current session's messages from the window and moves its local history file to the Recycle Bin (other participants keep theirs).

### Fixed
- Footer showed "NDI SDK NDI SDK WIN64 …"; it now shows just the SDK version number.

## [1.3.0] — 2026-12

### Changed
- Redesigned desktop UI (dark theme, NDI blue accent): chat bubbles with sender, recipient, time and priority badges; own messages aligned right; consecutive messages grouped; day separators; empty state.
- Single setup form with a Sender/Receiver mode switch replaces the duplicated tabs; NDI 6 discovery options moved to a collapsible "Advanced" section.
- After Start the setup collapses into a compact session bar (status, participant, session, source); remote receivers moved into a popup.
- Diagnostics log is collapsible and hidden by default.
- Compose box with placeholder and per-message priority selector (resets to normal after sending).
- Maximize/restore button, double-click title bar to maximize, maximized window respects the taskbar.
- Theme styles moved to `NDI-Chat/Themes/Dark.xaml`.

### Fixed
- Switching from Sender to Receiver no longer overwrites the saved Receiver profile with the Sender's values.

## [1.2.1] — 2026-07

### Added
- Community docs aligned with other NDI utils samples: `SECURITY.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `CHANGELOG.md`, GitHub PR template.
- `Processing.NDI.Lib.Licenses.txt` (NDI SDK third-party notices) shipped with the installer alongside the NDI runtime DLL.
- Root `THIRD-PARTY-LICENSES.txt` (hyphenated naming) matching commentary / intercom / gpio.

### Changed
- Repository renamed to **ndi-utils-chat** (`NDIConnected/ndi-utils-chat`).
- `INSTALLER-NOTICE.txt` references the NDI SDK license URL (`http://ndi.link/ndisdk_license`) and `Processing.NDI.Lib.Licenses.txt`.
- Installer packages license files under `{app}` and `{app}\Licenses\` consistently with sibling NDI utils projects.

## [1.2.0] — earlier

### Added
- Reference WPF app (hub sender + client receiver) for CHAT over NDI metadata.
- `NdiChat.Core` library and unit tests.
- Optional NDI 6 Discovery Server advertisers / receiver commands.
- Windows installer via Inno Setup.
