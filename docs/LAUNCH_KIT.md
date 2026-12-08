# AIQuotaBar v2.0 — High-Star Open-Source Launch Kit

Ready-to-publish release checklist and platform-native posts for **Show HN**, **Reddit (`r/ClaudeAI`, `r/LocalLLaMA`, `r/windows`)**, **X (Twitter)**, and **V2EX / Linux.do**.

---

## 1. Pre-Flight Release Checklist (5 Minutes)

1. Push commits and tag `v2.0.0` so GitHub Actions (`.github/workflows/ci-release.yml`) automatically compiles, runs all 12 tests, and publishes `AIQuotaBar.exe`, `AIQuotaBar-win-x64.zip`, and `SHA256SUMS.txt`:
   ```powershell
   git tag v2.0.0
   git push origin main --tags
   ```
2. Copy the released SHA-256 hashes from `SHA256SUMS.txt` into Scoop/WinGet manifests:
   ```powershell
   .\packaging\update_manifests.ps1 -Version "2.0.0" -ExeSha256 "<EXE_SHA>" -ZipSha256 "<ZIP_SHA>"
   ```
3. Set GitHub Repo About metadata:
   - **Description**: `~180 KB native Windows taskbar HUD for Claude Code, Codex & AI token burn — bottleneck-first 5h/7d pacing, 30d ROI & Burn Cards (zero Electron, 100% local)`
   - **Topics**: `windows`, `taskbar`, `claude-code`, `codex`, `ai-coding`, `token-tracker`, `wpf`, `csharp`, `developer-tools`, `local-first`
   - **Social Preview Image**: Upload `docs/assets/burn_card.png` (exact `1200×630` OG ratio!).

---

## 2. Show HN Post (Best Window: Tue–Thu 08:30–10:30 US Eastern)

**Title**:
`Show HN: AIQuotaBar – 180KB native Windows taskbar HUD for Claude Code & Codex burn (no Electron)`

**First Comment**:
> Hi HN! I got tired of getting blindsided by 7-day rolling caps when my 5-hour AI coding quota still looked green, and I really didn't want to run a 250MB Electron tray app just to watch three percentages.
>
> So I built **AIQuotaBar** in pure C#/WPF compiled with Windows' built-in `.NET Framework 4.x` (`csc.exe`) into a single **~180 KB `.exe`** with zero external runtime dependencies:
>
> - **Borderless native Windows 11/10 taskbar strip**: draws directly onto the taskbar with grayscale text, auto-docks on centered or left-aligned taskbars, hides in fullscreen apps.
> - **Bottleneck-first logic + time pacing ticks**: compares 5h vs 7d windows and shows whether you're relaxed, on track, or burning toward an early lockout (`~7h left`).
> - **Auto-detect multi-provider, 100% local**: scans local Claude Code (`~/.claude/projects`), OpenAI Codex (`~/.codex/sessions`, non-locking `FileShare.ReadWrite`), optional Antigravity CLI (`agy usage --json`), and optional read-only CC-Switch via OS-shipped `winsqlite3.dll`. Automatically hides any tool you don't have installed.
> - **30-day API-equivalent ROI & redacted Burn Card**: calculates your equivalent API value, prompt cache hit rate, and exports a privacy-safe 1200×630 PNG card (zero prompt text ever exported).
>
> Zero outbound HTTP requests, Privacy Mode built in, MIT licensed, builds in 2 seconds with `.\build.ps1`. Would love feedback on what other local AI CLIs (Cursor, OpenCode, Gemini CLI, etc.) you'd want auto-detected next!

---

## 3. Reddit (`r/ClaudeAI` & `r/LocalLLaMA`)

**Title**:
`I built a 180KB native Windows taskbar strip to track Claude Code & Codex token burn, 5h/7d pacing, and 30-day subscription ROI (zero Electron, 100% local)`

**Media**: Attach `docs/assets/hero.png` + `docs/assets/burn_card.png` as a 2-image gallery.

**Body**:
> macOS has great menu-bar quota monitors, so I built a native Windows equivalent that blends directly into the Windows 11/10 taskbar with zero frames and zero Electron bloat (~180 KB single `.exe`).
>
> **Highlights:**
> - Auto-detects **Claude Code**, **OpenAI Codex CLI**, **Antigravity**, and **CC-Switch** locally (automatically hides tools you don't use)
> - **Bottleneck-first rings + pacing ticks** so a 74% 5h bar never hides a 6.8% weekly cap
> - **1.25× cache-creation pricing + cache hit rate** + Top 3 heavy-context session burners
> - **One-click 30-day Burn & ROI Card PNG** (privacy-redacted, zero prompt text)
> - Built-in **English / 中文** switcher + Privacy Mode + 12 automated tests
>
> GitHub (MIT, prebuilt EXE + 2-second `csc.exe` source build): https://github.com/WenNinghan/AIQuotaBar

---

## 4. X / Twitter Thread (Hook + Visual)

**Tweet 1** *(attach `docs/assets/hero.png`)*:
> I built a **~180 KB** native Windows taskbar HUD for Claude Code, Codex & AI coding token burn.
>
> • Zero Electron, zero Node, zero telemetry (100% local)
> • Bottleneck-first 5h vs 7d pacing + runway alerts
> • 30-day API-equivalent ROI & cache hit rate
> • One-click privacy-safe Burn Card PNG
>
> Open-source (MIT): https://github.com/WenNinghan/AIQuotaBar

**Tweet 2** *(attach `docs/assets/burn_card.png`)*:
> My favorite part: one click exports a privacy-redacted 30-day Burn & ROI Card (never includes prompts or session titles).
>
> Compiles in 2 seconds on any Windows 10/11 machine with built-in `csc.exe` — or just grab the 180 KB `.exe` from Releases.

---

## 5. V2EX (`/go/create`) & Linux.do 中文首发帖

**标题**:
`[开源] 写了一个仅 180 KB、无框直融 Windows 11 任务栏的 AI 额度与回本监视器 AIQuotaBar v2.0（零 Electron / 纯本地 / 一键战报卡）`

**配图**: `docs/assets/zh/hero.png` + `docs/assets/zh/burn_card.png`

**正文要点**:
- 痛点共鸣：5h 额度还剩 74% 结果 7d 周限额只剩 6.8% 突然断粮；同时开 Claude Code / Codex / Antigravity / CC-Switch 不知道到底烧了多少等效美元、月费回没回本。
- 硬核卖点：纯 C# WPF + 系统自带 `csc.exe` 2 秒编译出 **~180 KB 单文件 EXE**，零 Electron、零外网请求、自动探测已装工具（没装 `agy` 也能即开即用）、内置中英双语 + 隐私模式 + 一键导出脱敏 30 天回本战报卡。
- 开源地址 + 欢迎提 PR 支持更多 CLI（Cursor / OpenCode / Gemini CLI 等）。
