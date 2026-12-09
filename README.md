<div align="center">

# AIQuotaBar

**A ~198 KB native Windows taskbar HUD for Claude Code, Codex & AI token burn**  
*Bottleneck-first 5h/7d pacing, 30-day subscription ROI, and one-click shareable Burn Cards — zero Electron, zero telemetry, 100% local.*

<p>
  <strong>English</strong> · <a href="README_CN.md">简体中文</a>
</p>

<p>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?style=flat-square&logo=windows11&logoColor=white" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/Binary-197.5%20KB%20Single%20EXE-10B981?style=flat-square" alt="197.5 KB Single EXE" />
  <img src="https://img.shields.io/badge/Runtime-Built--in%20.NET%204.x-7C3AED?style=flat-square" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/Privacy-100%25%20Local-F97316?style=flat-square" alt="100% Local" />
  <img src="https://img.shields.io/badge/UI-EN%20%2F%20%E4%B8%AD%E6%96%87-3B82F6?style=flat-square" alt="Bilingual EN/ZH" />
  <img src="https://img.shields.io/badge/License-MIT-64748B?style=flat-square" alt="MIT License" />
</p>

<br />

<img src="docs/assets/hero.png" alt="AIQuotaBar v2.0 Hero Showcase" width="96%" />

</div>

---

## Why AIQuotaBar?

If you code daily with **Claude Code**, **OpenAI Codex CLI**, **Antigravity (Gemini / Claude pools)**, or local proxies like **CC-Switch**, you hit three recurring frustrations:

1. **5-hour windows lie to you**: Your 5h pool shows `74%` remaining, so you kick off a huge refactor—only to get rate-limited mid-task because your **7-day rolling cap dropped to `6.8%`**. AIQuotaBar uses **bottleneck-first logic** to always surface whichever cap will hit zero first.
2. **Blind spending & subscription ROI**: Is your \$20 / \$100 / \$200 monthly coding plan actually paying for itself? AIQuotaBar incrementally parses your local session logs to compute **30-day API-equivalent value**, **subscription-only ROI multiplier** (excluding pay-as-you-go API channels), **prompt cache hit rate**, and **estimated 5h/7d dollar caps**.
3. **Why burn 300 MB of RAM on Electron just to watch three numbers?** AIQuotaBar compiles in 2 seconds using Windows' built-in `.NET Framework 4.x` (`csc.exe`) into a **197.5 KB (`202,240` bytes) single native `.exe`** with Per-Monitor DPI v2 support, zero runtime installs, and zero background servers.

| Capability | **AIQuotaBar v2.0** | Electron Tray Apps | Manual CLI Checks |
| :--- | :--- | :--- | :--- |
| **Binary Footprint** | **197.5 KB single `.exe`** (0 external deps) | 120–250 MB bundle | N/A |
| **Taskbar Integration** | **Borderless native Windows 11/10 strip** *(Win10 uses safe right-of-center fallback; drag to fine-tune)* | Floating widget / tray icon only | Context-switching terminal |
| **Auto-Detect Providers** | **Claude Code, Codex, Antigravity, CC-Switch** (hides uninstalled) | Usually single-vendor | Per-tool commands |
| **Privacy & Telemetry** | **100% local, zero outbound HTTP, Privacy Mode** | Often requires cookies / webviews | Local |
| **Social Sharing** | **One-click 1200×630 redacted Burn Card PNG** | Manual screenshots | None |

---

## Visual Tour

### 1. One-Click 30-Day AI Burn & ROI Card (`1200×630` PNG)

Share your monthly AI coding burn, ROI multiplier, 7-day trend, and model-family mix on X, Reddit, or Hacker News—**100% privacy-redacted (zero prompt text or session names ever exported)**:

<div align="center">
  <img src="docs/assets/burn_card.png" alt="AIQuotaBar 30-Day AI Burn & ROI Card" width="84%" />
</div>

### 2. Borderless Taskbar Strip & Dual-Tab Dashboard

<table>
  <tr>
    <td width="33%" align="center" valign="top">
      <br />
      <img src="docs/assets/popup.png" alt="AIQuotaBar Quota Tab" width="290" />
      <br />
      <sub><b>Quota Tab</b><br />Concentric 5h/7d rings · Time pacing ticks · Bottleneck alerts · Instant EN/中 switch</sub>
    </td>
    <td width="33%" align="center" valign="top">
      <br />
      <img src="docs/assets/popup_stats.png" alt="AIQuotaBar Stats By Source" width="290" />
      <br />
      <sub><b>Stats · By Source</b><br />30-day ROI & 7d sparkline · Channel mix bar · Claude Code + CC-Switch ledger · Share Card</sub>
    </td>
    <td width="34%" align="center" valign="top">
      <br />
      <img src="docs/assets/popup_models.png" alt="AIQuotaBar Stats By Model Family" width="290" />
      <br />
      <sub><b>Stats · By Model Family</b><br />Unified Gemini / GPT-Codex / Claude totals across channels · Top 3 session burners</sub>
    </td>
  </tr>
</table>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <h4>Idle Taskbar Strip (Borderless Native)</h4>
      <img src="docs/assets/strip.png" alt="Taskbar Strip Normal" width="320" />
      <p><sub>Draws crisp grayscale text directly onto the taskbar with zero frames. Auto-docks into centered or left-aligned Windows taskbars and hides in fullscreen apps.</sub></p>
    </td>
    <td width="50%" align="center" valign="top">
      <h4>Hover State (Native Fluent Highlight)</h4>
      <img src="docs/assets/strip_hover.png" alt="Taskbar Strip Hover" width="320" />
      <p><sub>Shows native Windows 11 subtle highlight + detailed 5h/7d bottleneck tooltip on hover; drag horizontally to pin a custom position.</sub></p>
    </td>
  </tr>
</table>

---

## Auto-Detect Local Data Sources & Privacy Pledge

AIQuotaBar makes **zero outbound network requests of its own**, never scrapes browser cookies, never hooks into other processes, and **automatically hides any provider not installed on your machine**:

| Provider | Local Source Scanned (Read-Only) | What Is Read |
| :--- | :--- | :--- |
| **Claude Code** | `CLAUDE_CONFIG_DIR/projects/**/*.jsonl` and `~/.claude/projects/**/*.jsonl` | Streaming-safe `message.id` deduplication (keeping final/max cumulative `output_tokens`) for `input`, `cache_creation` (1.25× write), `cache_read`, and `output` tokens across 5h/7d/30d. |
| **OpenAI Codex CLI** | `CODEX_HOME/sessions/**/*.jsonl`, `~/.codex/sessions/**/*.jsonl`, and `session_index.jsonl` | Shared non-locking reverse-tail reads (`FileShare.ReadWrite`) of `payload.rate_limits` (5h/7d remaining %, reset time, plan tag), `last_token_usage` / cumulative deltas, and optional local session titles. |
| **Antigravity (`agy`)** *(optional)* | Official CLI `agy usage --json` + `~/.gemini/antigravity*/brain/*/.system_generated/logs/transcript.jsonl` | Deadlock-free async stdout/stderr query of Gemini & Claude/GPT pool 5h/7d quotas and structurally parsed JSON response usage (`PLANNER_RESPONSE`/`CHECKPOINT`/nested `usage`). Hidden automatically if `agy.exe` is not installed. |
| **CC-Switch** *(optional)* | OS built-in `winsqlite3.dll` (WAL-safe read-only + `SQLITE_DONE` integrity check) on `~/.cc-switch/cc-switch.db` | Aggregate usage columns from `proxy_request_logs` only, granularly de-duplicated by timestamp/token fingerprint against native Claude Code/Codex/Antigravity. Never reads auth or API key tables. |

- **Privacy Mode & Safe Disk Cache**: By default (`"PersistConversationTitles": false`), raw session prompt titles are **never written to `data/cache.json` on disk** (sanitized to `Codex Session #1`, etc. before atomic save). Toggle **Privacy Mode** (`"PrivacyMode": true`) from the tray menu to also redact titles inside the live UI.
- **Safe Bug Dumps**: `--dump-data` prints redacted JSON to stdout only (never writes `data/last_dump.json` unless `--out <path>` is explicitly supplied; pass `--include-titles` only if you want raw titles).
- **Zero Idle Disk Churn**: Diagnostic `layout_debug.txt` is disabled unless launched with `--debug`, and all config/cache writes use atomic `.tmp` + `File.Replace`.
- **Windows 10 Compatibility Note**: On Windows 11, `TaskbarProbe` auto-detects the exact gap between `WidgetsButton` and `StartButton` (or system tray on left-aligned taskbars). On Windows 10 (where those XAML UIA IDs are absent), the strip gracefully falls back to a safe right-of-center taskbar dock and can be dragged horizontally to any preferred position.

---

## Quick Start (10 Seconds)

### Option 1: Download Prebuilt Single EXE (Recommended)

1. Grab `AIQuotaBar.exe` (and verify `SHA256SUMS.txt`) from **[Releases](https://github.com/WenNinghan/AIQuotaBar/releases)**;
2. Place it in any folder (e.g., `D:\Tools\AIQuotaBar\`) and double-click — zero installation required!

### Option 2: Build From Source in 2 Seconds (Zero Visual Studio / .NET SDK)

Every Windows 10/11 PC already ships with `.NET Framework 4.x`'s `csc.exe`:

```powershell
git clone https://github.com/WenNinghan/AIQuotaBar.git
cd AIQuotaBar
.\build.ps1
.\AIQuotaBar.exe
```

### Option 3: Package Manager Manifests (Scoop / WinGet)

Ready-to-publish manifests live under [`packaging/`](packaging/):
- Scoop manifest: [`packaging/scoop/aiquotabar.json`](packaging/scoop/aiquotabar.json)
- WinGet manifests: [`packaging/winget/`](packaging/winget/)

---

## CLI & Testing

```powershell
# Run the full C# unit & rendering test suite (20 automated tests, zero external deps)
.\run_tests.ps1   # or .\test.ps1

# Export a privacy-safe 1200x630 Burn Card PNG from your real local logs (or add --demo)
.\AIQuotaBar.exe --export-card burn_card.png --lang en

# Render full English or Chinese showcase screenshots offscreen
.\AIQuotaBar.exe --render-demo docs\assets --lang en
.\AIQuotaBar.exe --render-demo docs\assets\zh --lang zh

# Dump redacted snapshot JSON to stdout (add --out path.json to save to disk)
.\AIQuotaBar.exe --dump-data

# Enable layout diagnostics (writes data/layout_debug.txt)
.\AIQuotaBar.exe --debug
```

---

## Configuration (`data/settings.json`)

Auto-created on first run next to `AIQuotaBar.exe`:

```json
{
  "ShowRemaining": true,
  "ShowTaskbarStrip": true,
  "RefreshIntervalSeconds": 300,
  "Language": "auto",
  "HideUninstalledProviders": true,
  "PrivacyMode": false,
  "PersistConversationTitles": false,
  "EnableCodex": true,
  "EnableAntigravity": true,
  "EnableClaudeCode": true,
  "EnableCcSwitch": true,
  "AgyPath": "",
  "CodexHome": "",
  "ClaudeConfigDir": "",
  "CustomLeftDip": -1
}
```

Customize token unit prices and monthly subscription fees anytime via **`Pricing ↗`** in the Stats tab (`data/pricing.json`).

---

## Project Structure

```text
AIQuotaBar/
├── .github/workflows/ci-release.yml   # Windows CI build, test suite, smoke render & tagged GitHub Releases
├── app.manifest                       # Per-Monitor DPI v2 + Windows 10/11 compatibility manifest
├── build.ps1                          # 2-second single-file native compiler wrapper (csc.exe, /warn:4)
├── run_tests.ps1 / test.ps1           # Automated C# test runner (20 unit & PNG rendering tests)
├── packaging/                         # Scoop & WinGet manifests + release hash updater
├── tests/AIQuotaBarTests.cs           # Parser, pipe timeout, SQLite WAL, pricing, privacy, handle-leak & PNG tests
└── src/
    ├── AssemblyInfo.cs                # v2.0.0 metadata
    ├── L10n.cs                        # Zero-dep EN / ZH localization engine
    ├── Models.cs                      # Quota windows, auto-detect visibility & settings/cache store
    ├── Providers.cs                   # Lock-free Codex reader, async deadlock-free agy runner & Claude Code detector
    ├── TokenLedger.cs                 # Bounded-cache incremental scanner, 1.25x cache-write pricing & ROI math
    ├── WinSqliteReader.cs             # Zero-dep read-only winsqlite3.dll CC-Switch reader
    ├── BurnCardExporter.cs            # 1200x630 redacted Burn Card & 1600x900 Hero renderer
    ├── PopupWindow.cs                 # Borderless grayscale-rendered dual-tab dashboard
    ├── TaskbarStripWindow.cs          # Borderless draggable taskbar HUD (fullscreen-aware)
    ├── TaskbarProbe.cs                # Centered & left-aligned Windows taskbar gap prober
    ├── RingGauge.cs / Sparkline.cs    # Custom WPF vector rings & smooth Bézier trend chart
    ├── Icons.cs / Theme.cs            # Vector provider marks, Fluent light/dark palettes & DIN typography
    ├── Win32Helper.cs                 # Win32 Z-order, DPI scaling, theme & startup registry helpers
    └── Program.cs                     # Entry point, tray menu, single-instance guard & CLI flags
```

---

## License

Released under the [MIT License](LICENSE). Stars, Issues, and PRs are warmly welcome!
