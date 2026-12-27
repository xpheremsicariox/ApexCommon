# ApexCommon v1.6.1 — Installation

Install once in the Grand Theft Auto V root folder (beside `GTA5.exe`). All Apex plugins—including ApexTactics, ApexScene, and ApexCAD—share this single library. Do not place additional copies in `Plugins/` or `Plugins/LSPDFR/`.

| Package file | Destination / purpose |
| --- | --- |
| `ApexCommon.dll` | GTA V root (beside `GTA5.exe`) — required shared library |
| `ApexCommon.xml` | GTA V root — XML API documentation (optional) |
| `LICENSE` | MIT license information |
| `BUILD.txt` | Source commit identifier |
| `SHA256SUMS.txt` | SHA-256 checksums of packaged files |
| `INSTALL.md` | This installation guide |

- **Assembly identity:** `ApexCommon 1.3.0.0` (maintains binary compatibility across compiled Apex plugins)
- **File version:** `1.6.1.0`
- **Bundled third-party SDKs:** None

## Updating from Earlier Versions

1. Close Grand Theft Auto V completely.
2. Replace `ApexCommon.dll` (and optionally `ApexCommon.xml`) in your GTA V root folder beside `GTA5.exe`.
3. If upgrading from `v1.6.0` or older, delete `Plugins/ApexStatus.dll` if present—the standalone console host has been retired.
4. Keep your existing plugin `.ini` configuration files in `Plugins/LSPDFR/`.
