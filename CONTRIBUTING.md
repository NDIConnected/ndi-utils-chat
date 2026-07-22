# Contributing

Thank you for your interest in NDI Chat.

## Development setup

**Requirements**

- Windows 10/11 x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [NDI 6 SDK](https://ndi.video/) — place `Processing.NDI.Lib.x64.dll` under `native/` (see [native/README.md](native/README.md))
- Optional: [Inno Setup 6](https://jrsoftware.org/isinfo.php) for the Windows installer

**Build**

```bash
dotnet build NdiChat.sln -c Release
```

**Installer**

```bash
.\scripts\build-installer.ps1
```

See [README.md](README.md) for full details.

## Pull requests

1. Fork the repository and create a feature branch from `main`.
2. Keep changes focused — one logical change per PR.
3. Ensure `dotnet build NdiChat.sln -c Release` succeeds.
4. Update [CHANGELOG.md](CHANGELOG.md) for user-visible changes.
5. Open a PR against `NDIConnected/ndi-utils-chat` with a clear description and test notes.

## Code style

- Match existing naming and patterns in the file you edit.
- Keep metadata serialize/parse paths allocation-conscious where practical.
- Do not commit the NDI SDK tree, `native/*.dll`, build output (`bin/`, `obj/`, `publish_win_x64/`), installer binaries, or secrets.

## Reporting issues

Use [GitHub Issues](https://github.com/NDIConnected/ndi-utils-chat/issues). Include version, OS, and steps to reproduce.

**Security vulnerabilities** must not be posted as public issues. Use [GitHub Security Advisories](https://github.com/NDIConnected/ndi-utils-chat/security/advisories/new) instead. See [SECURITY.md](SECURITY.md).

## Code of conduct

This project follows the [Contributor Covenant](CODE_OF_CONDUCT.md). By participating, you agree to uphold it.

## License

By contributing, you agree that your contributions will be licensed under the same [MIT License](LICENSE) as the project.
