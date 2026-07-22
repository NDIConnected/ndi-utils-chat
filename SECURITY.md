# Security Policy

## Sample software notice

NDI Chat is **reference sample software** provided under the MIT license. It is **not officially supported** as a production product. Use at your own risk.

## Supported versions

Security fixes are applied on the `main` branch. There is no separate long-term support channel for older releases.

## Reporting a vulnerability

If you believe you have found a security issue, please **do not** open a public GitHub issue with exploit details.

Instead, report it through one of:

- [GitHub Security Advisories](https://github.com/NDIConnected/ndi-utils-chat/security/advisories/new) for this repository (preferred)
- Contact the maintainers via the channels listed in [CONTRIBUTING.md](CONTRIBUTING.md)

Include steps to reproduce, affected version, and impact if known.

## Known security posture

This sample exchanges chat messages over **NDI metadata** on the local network. There is **no authentication** or encryption on sender or receiver paths. Anyone who can reach the NDI hub source (or inject metadata toward a receiver) can read and send chat content for matching sessions.

Treat the NDI network as a trusted production LAN. Do not expose NDI discovery or media traffic to untrusted networks without appropriate isolation (VLAN, firewall, NDI Bridge policy, etc.).

For deployment guidance see [README.md](README.md).
