---
name: 安全软件拦截 / Security software alert
about: 报告专注实录在下载、解压或启动时遇到的安全提示
title: "[安全提示] "
labels: antivirus
---

请先核实文件来源。不要为了复现而关闭安全防护或运行可疑程序。如果怀疑下载文件被篡改或发现数据泄露，请按照仓库根目录的 SECURITY.md 寻找私密报告渠道。

**公开反馈请使用已脱敏的信息。** 请勿上传程序文件、个人数据库、设置文件、完整日志或隔离区文件。截图请遮挡用户名、路径、窗口标题、任务内容和个人标识。

## 环境

- Windows 版本与内部版本号
- 专注实录（FocusTrace）版本或提交号
- 获取方式（完整 ZIP 解压、源码构建或其他）
- 安全软件名称与版本（如 Microsoft Defender）或 Windows SmartScreen

## 提示与影响

- 哪一步触发提示（下载、解压、启动、开启记录或其他）
- 提示中的检测名称或类型
- 发生了什么（警告、阻止启动、隔离或其他）
- 公开的发布页链接或构建来源（请勿粘贴含令牌的下载链接）
- 如果发布者提供了 SHA-256，校验结果是否一致

## 可选附件

- [ ] 我已经检查过截图或提示摘录，确认不含私人信息。

Security alert reports are public. Redact personal information and avoid attaching executables, databases, settings, full logs or quarantined files. For suspected tampering or a data leak, see SECURITY.md.
