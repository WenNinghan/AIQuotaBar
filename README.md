<div align="center">

# AIQuotaBar

**一款极简、原生融入 Windows 11 任务栏的 AI 额度实时监视器**  
*一眼掌握 OpenAI Codex、Google Antigravity（Gemini 池 / Claude 池）真实可用额度与重置倒计时*

<p>
  <img src="https://img.shields.io/badge/Platform-Windows%2011-0078D4?style=flat-square&logo=windows11&logoColor=white" alt="Windows 11" />
  <img src="https://img.shields.io/badge/Size-~124%20KB%20Single%20EXE-10B981?style=flat-square" alt="124KB Native EXE" />
  <img src="https://img.shields.io/badge/Runtime-.NET%204.x%20Built--in-7C3AED?style=flat-square" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/Privacy-100%25%20Local-F97316?style=flat-square" alt="100% Local" />
  <img src="https://img.shields.io/badge/License-MIT-64748B?style=flat-square" alt="MIT License" />
</p>

<br />

<img src="docs/assets/hero.png" alt="AIQuotaBar Hero Showcase" width="92%" />

</div>

---

## ✨ 为什么做这个工具？

日常同时使用 **Codex** 和 **Antigravity（Gemini / Claude 模型池）** 写代码时，最容易踩两个坑：

1. **每次看额度都要切终端、敲命令或翻设置页**，打断心流；
2. **被 5 小时额度误导**：比如 Claude 的 5 小时额度还剩 `74%`，看似充裕，但 **7 天周限额只剩 `6.8%`**——真正决定你还能不能用的其实是周限额！

**AIQuotaBar** 把这三组核心额度直接无框融入 Windows 11 任务栏空白区，并用**「瓶颈优先」**逻辑把真正快见底的限额推到第一视觉层级，让你永远不被误导。

---

## 🖼️ 界面预览

<table>
  <tr>
    <td width="33%" align="center" valign="top">
      <br />
      <img src="docs/assets/popup.png" alt="AIQuotaBar Quota Tab" width="290" />
      <br />
      <sub><b>「额度」视图</b><br />双层同心环 · 时间基准刻度线 · 底部一行周期速览</sub>
    </td>
    <td width="33%" align="center" valign="top">
      <br />
      <img src="docs/assets/popup_stats.png" alt="AIQuotaBar Stats By Source" width="290" />
      <br />
      <sub><b>「统计 · 按来源」（v1.3.0）</b><br />30 天全平台回本 · 渠道占比彩条 · Claude Code / CC-Switch 独立卡</sub>
    </td>
    <td width="34%" align="center" valign="top">
      <br />
      <img src="docs/assets/popup_models.png" alt="AIQuotaBar Stats By Model Family" width="290" />
      <br />
      <sub><b>「统计 · 按模型家族」（v1.3.0）</b><br />跨渠道合并 Gemini / GPT / Claude 家族总账 · 吞金兽 Top 3</sub>
    </td>
  </tr>
</table>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <h4>任务栏常态（无框直融）</h4>
      <img src="docs/assets/strip.png" alt="Taskbar Strip Normal" width="320" />
      <p><sub>无白框、无割裂边框，直接绘制在任务栏底色上，自动对齐天气与开始菜单之间的空白区。</sub></p>
    </td>
    <td width="50%" align="center" valign="top">
      <h4>鼠标悬停态（原生高亮 + 完整明细）</h4>
      <img src="docs/assets/strip_hover.png" alt="Taskbar Strip Hover" width="320" />
      <p><sub>移入呈现 Windows 11 原生柔和圆角高亮，悬停即可查看 5h / 7d 余量与瓶颈提示，点击展开面板。</sub></p>
    </td>
  </tr>
</table>

---

## 🌟 核心特性

| 特性 | 说明 |
| :--- | :--- |
| 🎯 **瓶颈优先显示** | 自动比较 5 小时窗口与 7 天周限额，始终以**更低（更早用尽）的真实可用额度**为主视觉，彻底避免高 5h 额度带来的误判 |
| ⏱️ **时间基准刻度线 & 断粮预测** | 进度条上实时绘制「时间基准刻度线」，自动标注 **`宽裕`** / **`均衡`** / **`可放开用`** / **`约 Xh 见底`**，一眼看清当前节奏能否撑到重置 |
| 📊 **周期 Token 统计 & 美元上限反推** | 增量解析本周期内全部本机对话日志，精准汇总总 M Token、新输入 / 缓存命中率 / 输出，结合增量校准算法反推 5 小时与每周等效美元上限 |
| 🔥 **全平台统一总账 + 渠道占比 + 按模型合并** | 原生汇总 Codex + Antigravity + **Claude Code**（含写缓存计费），并支持零依赖只读补齐 **CC-Switch** 其他工具记录；顶部展示 30 天回本倍率、7 日燃烧曲线与渠道占比彩条，支持一键切换 **`按来源`** / **`按模型`**（把反重力 Claude 与自接 Claude Code 合并看总账）及跨渠道 **吞金兽 Top 3** |
| 🪟 **原生融入 Windows 11 任务栏** | 零外框直接绘制，自动读取浅色 / 深色任务栏主题，通过 UI Automation 自动避开天气按钮与开始菜单，全屏看视频/游戏时自动隐藏 |
| 🎨 **精致现代排版** | 采用 `MiSans`（中文界面）+ `Bahnschrift`（DIN 风格几何数字 + 大小号错落 `%`），无任何老式 Win32 标题栏与关闭叉号 |
| 🪶 **极致轻量，零运行依赖** | 纯 C# WPF 原生编译，单文件仅 **~110 KB**，直接利用 Windows 自带的 .NET Framework 4.x，无需安装 Electron / Node / Python 运行时 |
| 🔒 **100% 纯本地，零隐私风险** | **不抓取 Cookie、不破解内部端口、不上传任何数据到外部服务器**；仅读取本地 Codex 会话日志与调用官方 `agy usage --json` |
| 🖱️ **自由拖动 & 便捷操作** | 任务栏条支持**按住左右拖动**微调位置并自动记忆；支持一键切换 `显示：剩余 / 已用`、手动刷新、开机自启与本地缓存兜底 |

---

## 🔌 数据源机制

AIQuotaBar 只使用**官方公开且纯本地**的数据渠道：

| 卡片 | 数据来源 | 读取内容 |
| :--- | :--- | :--- |
| **Codex** | 自动扫描 `CODEX_HOME/sessions/**/*.jsonl` 与 `~/.codex/sessions/**/*.jsonl` | 最新会话中的官方 `payload.rate_limits`（7 天窗口余量、重置时间戳、`Pro` 等套餐标识） |
| **Antigravity (`Gemini 池`)** | 调用官方 CLI：`agy usage --json` | `Gemini Models` 模型组的 5 小时 & 7 天精确剩余比例与重置时间 |
| **Claude (`反重力池`)** | 同一次 `agy usage --json` 调用 | `Claude and GPT models` 模型组的 5 小时 & 7 天精确剩余比例与重置时间 |
| **Claude Code (`自接 / API`)** | 自动扫描 `CLAUDE_CONFIG_DIR/projects` 与 `~/.claude/projects/**/*.jsonl` | 独立记录 `input`、`cache_creation`（1.25× 写缓存）、`cache_read`、`output`，并入全平台总账与 Claude 家族汇总（不污染反重力额度反推） |
| **其他工具（可选 CC-Switch 补齐）** | 通过 Windows 内置 `winsqlite3.dll` 只读查询 `~/.cc-switch/cc-switch.db` 的 `proxy_request_logs` | 自动去重补齐其余工具（如 `workbuddy`、`dsh` 等）用量，绝不读取密钥表，不重复计入 Codex/Antigravity |

> 当网络波动或 CLI 暂时不可用时，界面会自动回退到本地 `data/cache.json` 并显示 `缓存 · X分钟前` 标签，不会出现空白闪烁。

---

## 🚀 快速开始

### 方式一：直接下载预编译程序（推荐）

1. 前往本仓库的 **[Releases](https://github.com/WenNinghan/AIQuotaBar/releases)** 页面下载最新的 `AIQuotaBar.exe`；
2. 放在任意目录（如 `D:\Tools\AIQuotaBar\` 或 `G:\AIQuotaBar\`）双击即可运行；
3. 如需监控 Antigravity / Claude 额度，请确保已安装并登录官方 [Antigravity CLI (`agy`)](https://antigravity.google/docs/cli/reference)：
   ```powershell
   # Windows PowerShell 安装官方 agy CLI（可选 -d 指定安装盘符，不占 C 盘）
   irm https://antigravity.google/cli/install.ps1 | iex
   ```

### 方式二：2 秒本地源码编译（无需安装 Visual Studio）

Windows 10 / 11 自带 `.NET Framework 4.x` 编译器 `csc.exe`，克隆仓库后一条命令即可编译出单文件 `AIQuotaBar.exe`：

```powershell
git clone https://github.com/WenNinghan/AIQuotaBar.git
cd AIQuotaBar
.\build.ps1
.\AIQuotaBar.exe
```

---

## 🖱️ 交互与配置

| 操作 | 效果 |
| :--- | :--- |
| **左键单击任务栏条 / 托盘图标** | 展开或收起悬浮详情面板（点击外部或按 `Esc` 收起） |
| **按住任务栏条左右拖动** | 微调任务栏水平停靠位置，松手后自动保存到 `data/settings.json` |
| **右键任务栏条 / 托盘图标** | 展开快捷菜单：立即刷新、切换剩余/已用、恢复默认位置、隐藏常驻条、开机自启、退出 |
| **底部 `显示：剩余 / 已用`** | 全局实时切换百分比与环形进度条的展示方向 |
| **底部 `开机自启：开 / 关`** | 一键写入或移除当前用户注册表启动项 `HKCU\...\Run\AIQuotaBar` |

### 可选自定义配置（`data/settings.json`）

程序首次运行后会在同目录 `data/` 下生成配置与缓存文件，支持手动指定自定义路径：

```json
{
  "ShowRemaining": true,
  "ShowTaskbarStrip": true,
  "RefreshIntervalSeconds": 300,
  "AgyPath": "",
  "CodexHome": "",
  "CustomLeftDip": -1
}
```

- `AgyPath`：留空时自动从系统 `PATH` 和 `%LOCALAPPDATA%\agy\bin\agy.exe` 查找；也可手动填入自定义路径（如 `G:\agy\bin\agy.exe`）。
- `CodexHome`：留空时自动读取环境变量 `CODEX_HOME` 与 `%USERPROFILE%\.codex`；也可手动指定迁移后的 Codex 目录。

---

## 📁 项目结构

```text
AIQuotaBar/
├── build.ps1                    # 一键原生编译脚本（调用系统自带 csc.exe）
├── LICENSE                      # MIT 开源协议
├── README.md                    # 项目文档
├── docs/assets/                 # 界面展示图
└── src/
    ├── Program.cs               # 入口、单实例互斥、托盘图标、定时刷新与预览渲染
    ├── Models.cs                # 数据模型、瓶颈判定（GetBottleneck）与本地缓存读写
    ├── Providers.cs             # Codex JSONL 解析器、Antigravity CLI 调用与时间格式化
    ├── TokenLedger.cs           # 多源 Token 增量扫描（Codex/Antigravity/Claude Code/CC-Switch）、ROI 与 Top 3 分析
    ├── WinSqliteReader.cs       # 基于 Windows 内置 winsqlite3.dll 的零依赖只读 CC-Switch 用量读取器
    ├── Sparkline.cs             # 平滑贝塞尔 7 日燃烧趋势折线图与悬停提示控件
    ├── Theme.cs                 # 浅色/深色主题调色板、告警色阶与 MiSans/Bahnschrift 字体定义
    ├── Icons.cs                 # OpenAI / Antigravity / Claude 矢量与高清图标绘制
    ├── RingGauge.cs             # 单环/双层同心进度环与错落百分号排版控件
    ├── TaskbarStripWindow.cs    # 无边框任务栏常驻条（支持拖动微调、全屏避让与智能 Z 序）
    ├── TaskbarProbe.cs          # UI Automation 只读探测天气按钮与开始菜单间隙
    ├── PopupWindow.cs           # 无边框现代圆角详情卡片弹窗
    └── Win32Helper.cs           # Win32 窗口属性、DPI 换算、主题读取与开机自启
```

---

## 📄 License

本项目基于 [MIT License](LICENSE) 开源，欢迎 Star、Fork 与 PR。
