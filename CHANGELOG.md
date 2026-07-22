# Changelog

All notable changes to NDI Chat / CHAT over NDI are documented here.

Format based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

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
