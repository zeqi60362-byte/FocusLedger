# 专注实录 · FocusTrace 隐私说明

[English](#english) · [返回项目介绍](README.md)

本文说明 Windows 桌面版如何处理数据。请仅用它记录自己的活动。**全新安装默认暂停自动记录。** 启用后程序会记住开关状态，关闭窗口只会将程序收进系统托盘。要停止采集，请暂停记录或从托盘退出。

## 自动记录时会处理什么

开启后，程序约每 5 秒采样一次，结合下面的信号估算专注、分心和离席时长。

| 数据 | 处理方式 |
| --- | --- |
| 前台窗口 | 保存时间、窗口句柄、进程名、标题和分类。标题可能包含文件名、网站、搜索词、邮件主题或聊天对象。 |
| 键鼠和系统状态 | 保存按键次数、鼠标事件次数、空闲秒数与锁屏状态。程序不保存键码、输入文字、指针坐标或点击目标。 |
| 画面变化 | 在内存中短暂读取前台窗口区域的画面，缩小至 9 × 8 像素以计算变化。只保存 64 位图像指纹和变化值，不保存截图。 |
| 媒体 | 若 Windows 提供媒体会话信息，程序会保存播放状态、应用名和媒体标题。媒体可能来自后台应用。程序不录制系统声音，也不使用摄像头或麦克风。 |

自动记录不读取剪贴板、浏览历史或文档正文。你选择导入的计时器文件、节假日文件和播放的音乐由相应功能单独读取。暂停自动记录后，手动专注、计时、计划和设置仍可使用并保存。

## 数据存放在哪里

程序无需账号，没有内置云同步、遥测或自动崩溃上传。默认数据目录 `本地数据/` 位于 `FocusTrace.exe` 旁边。**数据库和设置文件未加密**，有权限访问该目录的人可以读取它们。如果程序放在共享或同步目录，其他软件可能复制这些数据。

| 位置 | 内容 |
| --- | --- |
| `data.db` 及 SQLite 辅助文件 | 自动样本、手动专注时段、自定义规则、计时任务及结果、计划、导入的计时器和节假日记录。 |
| `settings.json` | 记录开关、排除列表、保留偏好、使用场景、语言、主题、音量和所选音频文件或文件夹路径。 |
| `crash.log` 等诊断文件 | 发生异常时可能写入错误信息、调用栈和本机路径。 |
| `导出/` | 主动导出的今日 CSV，含起止时间、时长、进程名、状态、权重和规则标识，不含窗口标题。 |

如果主动启用开机启动，程序还会在当前 Windows 用户的启动项中保存程序路径。使用 `--db` 指定其他数据库时，请单独管理对应文件。

## 如何控制和删除

- 在「偏好设置 → 隐私与数据」按进程名**排除应用**。该进程位于前台时，程序会在写入前丢弃新样本。排除不删除过去的记录，也不会屏蔽 Windows 从后台报告的媒体信息。处理敏感内容前，建议先暂停自动记录。
- **默认保留全部历史**。若主动设置按天清理，启动时会从默认数据库移除超过期限的自动样本。相关统计随之变化，手动记录和计划会保留。
- 点击「**清除自动记录**」并确认后，程序会暂停采集，删除自动样本、相关统计和标注。手动记录、计时任务、导入数据、个人规则、计划、设置、日志和已导出的文件仍会保留。
- 如需**清除整份本地数据**，先关闭开机启动，从托盘退出。确认无需保留后删除对应版本的 `本地数据/` 目录。其他目录中的导出、备份、同步副本和另行指定的数据库需分别处理。

发布截图或反馈问题前，请遮挡窗口标题、任务名称和文件路径。不要上传自己的数据库、设置文件或未经检查的日志。

---

## English

[Project overview](README.en.md)

This notice covers the FocusTrace Windows desktop app. Use it for your own activity only. **Automatic tracking is off on a fresh installation.** FocusTrace remembers your choice. Closing the window leaves it running in the system tray. Pause tracking or quit from the tray to stop collection.

### What tracking processes

When enabled, the app samples activity about every five seconds to estimate focus, distraction and time away.

| Data | Processing |
| --- | --- |
| Foreground window | The app saves the time, window handle, process name, window title and classification. Titles can reveal filenames, sites, search terms, email subjects or contact names. |
| Input and system state | It saves counts of keyboard and pointer events, idle time and lock state. It does not store key codes, typed text, pointer coordinates or click targets. |
| Visual changes | The app briefly reads the foreground window area in memory and reduces the image to 9 × 8 pixels. It saves a 64-bit image fingerprint and a change score. Screenshots are never saved. |
| Media | When available, Windows supplies playback state, app name and media title. These may come from a background app. FocusTrace stores this metadata. It does not record system audio or use the camera or microphone. |

Tracking does not read the clipboard, browser history or document text. Import and playback features separately read the timer, holiday and audio files you select. You can still save manual logs, timers, plans and preferences while tracking is paused.

### Storage

FocusTrace requires no account and has no built-in cloud sync, telemetry or automatic crash uploads. The default data folder, `本地数据/`, sits beside `FocusTrace.exe`. **The database and settings are unencrypted.** Anyone with access to this folder can read them. Shared folders and sync software may copy the data elsewhere.

| Location | Contents |
| --- | --- |
| `data.db` and SQLite sidecar files | Automatic samples, manual logs, custom rules, timer tasks and results, plans, imported timer records and holidays. |
| `settings.json` | Tracking preference, exclusions, retention, work profiles, language, theme, volume and the path to the selected audio file or folder. |
| Diagnostic files such as `crash.log` | Errors can include stack traces and local paths. |
| `导出/` | Daily CSV files you export. They include start and end times, duration, process, state, weight and rule identifier. Window titles are omitted. |

Enabling startup with Windows also saves the executable path in your Windows account's startup entries. If you specify another database with `--db`, manage that file separately.

### Your controls

- In **Settings → Privacy & data**, exclude an app by executable name. The app discards new samples for that foreground process before storage. Earlier records remain. Windows may still report media metadata from a background app. Pause tracking before working with sensitive information.
- **History is kept indefinitely by default.** With a retention period enabled, startup removes older automatic samples from the default database. Historical reports change accordingly. Manual logs and plans remain.
- Select **Clear tracked activity** and confirm to pause tracking and remove automatic samples, related summaries and annotations. Manual logs, timer tasks, imports, personal rules, plans, preferences, logs and exports remain.
- To **remove all local data**, disable startup with Windows and quit from the tray. Once you are sure you no longer need the data, remove that copy's `本地数据/` folder. Manage any separate exports, backups, synced copies and custom databases independently.

Before sharing screenshots or reporting an issue, hide window titles, task names and file paths. Keep your database, settings and unreviewed logs private.
