<p align="center"><img src="assets/apex-banner.png" alt="ApexCommon — Apex Development" width="100%"></p>
<h1 align="center">ApexCommon v1.6.1</h1>
<p align="center"><strong>ApexCommon is required for all Apex plugins to work</strong></p>
<p align="center"><a href="https://github.com/xpheremsicariox/ApexCommon/releases/latest"><img src="https://img.shields.io/badge/DOWNLOAD_v1.6.1-0079c8?style=for-the-badge&logo=github&logoColor=white" alt="Download v1.6.1"></a></p>

Shared runtime core for the Apex LSPDFR plugin suite, including **ApexTactics**, **ApexScene**, and **ApexCAD**.

---

### Highlights in v1.6.1

- **Siren Exit-Cutoff & ELS Legacy Bridge (`ElsCompatibilityBridge`)** — Indexes installed ELS VCF models (`ELS/*.xml`) and reads `Toggle_SIRN` from `ELS.ini` to silence audible player sirens on exit while keeping Code 3 emergency lighting active and leaving silent Code 2 cruisers untouched.
- **Policing Redefined Partner & Custody Integration (`PolicingRedefinedBridge`, `CustodyBridge`)** — Binds `BackupAPI.IsPedPartner(Ped)`, `PedAPI.IsPedBackupPed(Ped)`, `PedAPI.IsPedArrested(Ped)`, and `PedAPI.IsPedGrabbed(Ped)` alongside `TrafficControlAPI`.
- **Destination-Aware Backup Dispatch (`BackupDispatchBridge`)** — Dispatches Code 3 patrol (`LocalPatrol`) and EMS (`Ambulance`) units to target coordinates via Policing Redefined without stalling calling game fibers, returning `BackupRequestStatus.Unavailable` cleanly for caller-managed LSPDFR fallback.
- **Voice Dispatch PTT Detection (`VoiceDispatchBridge`)** — Detects active radio Push-To-Talk bindings for BlueLine Realism (with optional provider overrides and controller chord support) and broadcasts `ApexSuiteBus.IsRadioPttActive` for automatic siren ducking and prompt suspension.
- **Shared Scene & Cross-Domain APIs (`Scenes/`)** — Provides vehicle-bound range checks (`SmartInteraction`), single-slot keyboard/controller prompts (`InteractionPrompt`), arrest/escort-safe entity and blip cleanup (`SceneCleanup`), and cross-AppDomain callout feeds (`CalloutSession`, `CalloutFeed`).
- **Single-DLL Root Package** — Retires the standalone `ApexStatus` plugin and removes legacy Ultimate Backup and Stop The Ped reflection probes while keeping assembly identity `1.3.0.0` (file version `1.6.1.0`) for drop-in binary compatibility.

See the [Scene Integration Guide](docs/SCENES.md), [Installation Guide](docs/RELEASE-PACK.md), and [v1.6.1 Release Notes](docs/changes/v1.6.1.md).

---

### Core Modules Overview

| Component | Purpose |
| --- | --- |
| `ApexSuiteBus` & `ApexHudRenderer` | Cross-plugin state bus, movable normalized HUD layout (`SharedHudLayout`), and shared rendering helpers |
| `ElsCompatibilityBridge` & `NativeSafe` | Per-model ELS VCF detection, exit siren cutoff, damage-preserving extra toggles, and safe RPH native wrappers |
| `PolicingRedefinedBridge` | Optional Policing Redefined traffic control (`SlowAtPosition`, `StopAtPosition`) and partner/backup ped checks |
| `BackupDispatchBridge` | Code 3 patrol and medical backup dispatch with per-session diagnostic history (`SuiteDiagnostics`) |
| `VoiceDispatchBridge` | BlueLine Realism radio Push-To-Talk state detection and panic backup routing |
| `SmartInteraction` & `InteractionPrompt` | Vehicle bumper/window proximity checks and coordinated keyboard/controller interaction prompts |
| `CustodyBridge`, `SceneCleanup` & `CalloutSession` | Arrest/escort verification, safe entity/blip/route disposal, and cross-domain callout lifecycle events |
| `SafeExecution`, `WorldScanCache` & `FrameTaskBudget` | Fiber fault isolation, cached nearby entity scans, and FPS-aware AI task budgeting |

---

### Installation

Place **`ApexCommon.dll`** directly in your main **Grand Theft Auto V** folder (beside `GTA5.exe`). Do not place a second copy inside `Plugins/` or `Plugins/LSPDFR/`.

```text
Grand Theft Auto V/
├── GTA5.exe
├── ApexCommon.dll        <-- Required shared library (v1.6.1 / assembly 1.3.0.0)
├── ApexCommon.xml        <-- Optional XML API docs for developers
└── Plugins/
    └── LSPDFR/
        ├── ApexTactics.dll
        ├── ApexScene.dll
        └── ApexCAD.dll
```

If upgrading from `v1.6.0` or earlier, overwrite `ApexCommon.dll` beside `GTA5.exe` and delete `Plugins/ApexStatus.dll` if it is still present. Existing plugin `.ini` files can remain untouched.

---

### Building & Testing

- **Portable Scene & Cross-Domain Tests:**
  ```bash
  dotnet run --project tests/SceneChecks.csproj -c Release
  ```
- **Release Build (.NET SDK, x64, .NET Framework 4.8):**
  No `libs/` folder or local game DLL is needed. NuGet restores exact compile-time RagePluginHook 1.124.0 and RAGENativeUI 1.9.3 pinned in `packages.lock.json`; neither is copied to build output or shipped. LSPDFR signatures come from the source-built reference project in `references/LspdfrReference` (assembly identity `LSPD First Response` 0.4.0.0, exact duty-event delegate and pursuit/arrest signatures used by Apex plugins); its output is compile-time only and never shipped.
  ```bash
  dotnet restore ApexCommon.csproj
  dotnet build ApexCommon.csproj -c Release --no-restore
  ```
  All three references are compile-time/private-assets only, so ApexCommon does not redistribute RagePluginHook, LSPDFR, or RAGENativeUI and does not gain a new runtime dependency merely from the reference setup. Existing LSPDFR arrest checks remain optional runtime reflection probes. See [Public Release Gate](docs/PUBLIC-RELEASE.md).

[GNU General Public License v3.0](LICENSE)

Copyright (c) 2026 PHEREM SICARIO. Distributed versions must remain GPL-3.0, keep copyright and license notices, mark changes, and provide corresponding source.

<p align="center"><strong>APEX DEVELOPMENT</strong><br>Created by Pherem Sicario · © 2026</p>
