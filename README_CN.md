<div align="center">

# AIQuotaBar

**一款仅 197.5 KB、无框直融 Windows 11/10 任务栏的 AI 额度与 Token 燃烧监视器**  
*瓶颈优先 5h/7d 监控、时间基准刻度线、30 天全平台回本总账与一键战报卡 —— 零 Electron、零遥测、100% 纯本地。*

<p>
  <a href="README.md">English</a> · <strong>简体中文</strong>
</p>

<p>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?style=flat-square&logo=windows11&logoColor=white" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/Size-197.5%20KB%20Single%20EXE-10B981?style=flat-square" alt="197.5 KB Native EXE" />
  <img src="https://img.shields.io/badge/Runtime-.NET%204.x%20Built--in-7C3AED?style=flat-square" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/Privacy-100%25%20Local-F97316?style=flat-square" alt="100% Local" />
  <img src="https://img.shields.io/badge/UI-EN%20%2F%20%E4%B8%AD%E6%96%87-3B82F6?style=flat-square" alt="中英双语" />
  <img src="https://img.shields.io/badge/License-MIT-64748B?style=flat-square" alt="MIT License" />
</p>

<br />

<img src="docs/assets/zh/hero.png" alt="AIQuotaBar v2.0 主视觉" width="96%" />

</div>

---

## 为什么做 AIQuotaBar？

日常同时使用 **Claude Code**、**OpenAI Codex CLI**、**Antigravity（Gemini / Claude 池）** 与 **CC-Switch** 写代码时，最容易遇到三个痛点：

1. **被 5 小时额度误导**：5h 池还剩 `74%`，看似充裕，但 **7 天周限额只剩 `6.8%`**——真正决定你还能不能写下去的是周限额。AIQuotaBar 用**「瓶颈优先」**逻辑，始终把最先见底的限额推到第一层级。
2. **订阅到底回本没有、哪个会话最烧钱**：自动增量扫描本机日志，精准汇总近 30 天等效 API 费用、订阅池专属回本倍率（自动剔除按量自费 API）、缓存命中率、7 日趋势曲线及跨渠道 **吞金兽 Top 3**。
3. **不想为了看三个数字常驻 300 MB 的 Electron**：纯 C# WPF 原生编译，直接调用 Windows 自带的 `.NET Framework 4.x`（`csc.exe`），单文件仅 **197.5 KB（`202,240` 字节）**，内置 Per-Monitor DPI v2 清单，零运行依赖、零常驻后台服务。

---

## 核心界面与 v2.0 新特性

### 1. 一键导出「30 天 AI 编程回本战报卡」（`1200×630` PNG）

在「统计」页点击 **`战报卡 ↗`** 或右键托盘菜单一键导出，**自动隐私脱敏（绝不导出任何会话标题或 Prompt 内容）**，直接发 V2EX / X / Reddit / 朋友圈：

<div align="center">
  <img src="docs/assets/zh/burn_card.png" alt="AIQuotaBar 30天算力回本战报卡" width="84%" />
</div>

### 2. 无框任务栏直融 + 双 Tab 详情面板（支持一键切换 EN / 中）

<table>
  <tr>
    <td width="33%" align="center" valign="top">
      <br />
      <img src="docs/assets/zh/popup.png" alt="额度视图" width="290" />
      <br />
      <sub><b>「额度」视图</b><br />双层同心环 · 时间基准刻度线 · 断粮预测 · 顶部一键切 EN/中</sub>
    </td>
    <td width="33%" align="center" valign="top">
      <br />
      <img src="docs/assets/zh/popup_stats.png" alt="统计按来源" width="290" />
      <br />
      <sub><b>「统计 · 按来源」</b><br />30 天回本总账 · 7 日曲线 · 渠道占比 · Claude Code / CC-Switch · 一键战报卡</sub>
    </td>
    <td width="34%" align="center" valign="top">
      <br />
      <img src="docs/assets/zh/popup_models.png" alt="统计按模型" width="290" />
      <br />
      <sub><b>「统计 · 按模型家族」</b><br />跨渠道合并 Gemini / GPT-Codex / Claude 总账 · 吞金兽 Top 3</sub>
    </td>
  </tr>
</table>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <h4>任务栏常态（无框直融）</h4>
      <img src="docs/assets/zh/strip.png" alt="任务栏常态" width="320" />
      <p><sub>无边框直接绘制在任务栏底色上，自动适配居中与左对齐任务栏，全屏视频/游戏自动隐藏，按住可左右拖动微调。</sub></p>
    </td>
    <td width="50%" align="center" valign="top">
      <h4>鼠标悬停态（原生柔和圆角高亮）</h4>
      <img src="docs/assets/zh/strip_hover.png" alt="任务栏悬停" width="320" />
      <p><sub>移入呈现 Windows 11 原生柔和圆角高亮与 5h/7d 完整瓶颈明细提示，单击展开详情面板。</sub></p>
    </td>
  </tr>
</table>

---

## 自动探测机制与隐私透明说明

AIQuotaBar **自身不发起任何外网请求、不抓 Cookie、不注入其他进程**；默认开启**自动探测并隐藏未安装工具**（即使本机没装 `agy`，纯 Claude Code / Codex 用户也能 10 秒零配置开箱即用）：

| 数据源 | 只读扫描路径 | 读取内容 |
| :--- | :--- | :--- |
| **Claude Code** | `CLAUDE_CONFIG_DIR/projects/**/*.jsonl` 与 `~/.claude/projects/**/*.jsonl` | 按 `message.id` 流式去重（保留最终累计最大 `output_tokens`），统计 `input`、`cache_creation`（1.25× 写缓存）、`cache_read`、`output` |
| **OpenAI Codex CLI** | `CODEX_HOME/sessions/**/*.jsonl`、`~/.codex/sessions/**/*.jsonl` 与 `session_index.jsonl` | 共享非独占尾块逆向扫描（`FileShare.ReadWrite`）读取 `payload.rate_limits`（5h/7d 剩余比例、重置时间、套餐标签）、增量 Token 与会话标题 |
| **Antigravity (`agy`)** *（可选）* | 调用官方 CLI `agy usage --json` + `~/.gemini/antigravity*/brain/*/.system_generated/logs/transcript.jsonl` | 异步双流无死锁读取 Gemini 池 / Claude&GPT 池 5h/7d 额度，并结构化解析 JSON 响应事件（彻底免疫工具输出伪造 Token）；未安装 `agy.exe` 时自动隐藏 |
| **CC-Switch** *（可选）* | 通过 Windows 内置 `winsqlite3.dll`（WAL 安全只读 + `SQLITE_DONE` 完整性校验）查询 `~/.cc-switch/cc-switch.db` | 仅查询 `proxy_request_logs` 用量列并按时间戳/Token 指纹细粒度去重，绝不读取密钥/认证表 |

- **隐私模式与默认脱敏落盘**：默认 `PersistConversationTitles: false`，绝不将原始会话首句明文写入磁盘 `data/cache.json`；右键托盘亦可一键开启「隐私模式」同步隐藏界面标题；`--dump-data` 仅输出脱敏 JSON 至标准输出（仅显式传 `--out <path>` 时才落盘）。
- **零静默写盘与原子持久化**：`layout_debug.txt` 默认关闭（仅 `--debug` 开启），配置与缓存均使用 `.tmp` + `File.Replace` 原子写入。
- **Windows 10 适配说明**：Windows 11 下自动探测居中/左对齐任务栏空白间隙；Windows 10 下因无 Win11 XAML `StartButton`/`WidgetsButton` 控件 ID，将自动降级到任务栏中右安全区，按住左右拖动即可永久固定偏好位置。

---

## 快速开始

### 方式一：直接下载单文件（推荐）
前往 **[Releases](https://github.com/WenNinghan/AIQuotaBar/releases)** 下载最新 `AIQuotaBar.exe`（附 `SHA256SUMS.txt`），放任意目录双击即可运行。

### 方式二：2 秒本机源码编译（无需安装 Visual Studio）
```powershell
git clone https://github.com/WenNinghan/AIQuotaBar.git
cd AIQuotaBar
.\build.ps1
.\run_tests.ps1   # 运行全部 20 项自动化单元测试与 PNG 渲染校验（也可运行 .\test.ps1）
.\AIQuotaBar.exe
```

### 常用 CLI 参数
- `.\AIQuotaBar.exe --export-card card.png --lang zh`：从本机真实日志导出 1200×630 战报卡（加 `--demo` 使用演示数据）
- `.\AIQuotaBar.exe --dump-data`：输出脱敏后的完整 JSON 快照
- `.\AIQuotaBar.exe --debug`：开启布局诊断日志

---

## License

基于 [MIT License](LICENSE) 开源，欢迎 Star、Fork 与 PR。
