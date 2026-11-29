# FolderGate

![FolderGate icon](Assets/FolderGate-icon.png)
![Uploading image.png…]()

A lightweight Windows tool that locks folders behind a master password. Single exe, no service, no network, no runtime dependencies.

轻量 Windows 文件夹加锁工具：主密码管理，单文件 exe，无需服务、不联网、无运行时依赖。

> Windows 11 / 10 (x64) · .NET Framework 4.8 (built in / 系统自带)

## Features / 功能

- Lock / unlock folders with NTFS-REFS ACL deny rules / 通过 NTFS-REFS ACL 拒绝项加锁与解锁
- Full unlock and temporary unlock (until screen lock, idle, or a chosen time) / 完全解锁与临时解锁
- Auto re-lock on screen lock, sleep, idle, or exit / 锁屏、休眠、空闲、退出时自动重锁
- Tray icon, global hotkey, Explorer context menu, and startup option / 托盘、全局热键、资源管理器右键菜单、开机自启
- PBKDF2 master password, one-time recovery code, and cooldown after 5 failed attempts / PBKDF2 主密码、一次性恢复码、5 次失败后冷却
- Modern minimal UI drawn with GDI+, custom multi-size folder-lock icon / GDI+ 现代简约界面，自定义多尺寸文件夹锁图标

## Quick start / 快速开始

1. Run `FolderGate.exe`, set a master password, and save the recovery code.  
   运行 `FolderGate.exe`，设置主密码并抄写恢复码。
2. Add a folder with the button or by drag-and-drop, then click **Lock**.  
   用「添加文件夹」按钮或拖放添加文件夹，然后点「加锁」。
3. Click **Unlock** to access it; choose full unlock or a temporary mode.  
   点「解锁」访问，选择完全解锁或临时解锁。
4. Closing the window minimizes to tray; use the tray menu to lock all or exit.  
   关闭窗口会最小化到托盘；托盘菜单可一键全部锁定或退出。

> **Note / 注意**: Locking is not encryption. Use a Windows login password and `Win+L` when you leave.  
> 加锁不等于加密。请给 Windows 账户设置登录密码，离开时用 `Win+L` 锁屏。

## Build / 编译

```bat
python build.py
```

Optional icon regeneration / 可选重新生成图标：

```bat
pip install resvg-py pillow
python Assets/generate_icon.py
```

## Credit / 图标来源

Icon glyph from [Tabler Icons](https://tablericons.com/icon/folder-lock) `folder-lock` (MIT). See `Assets/LICENSE-tabler-icons.txt`.

Full documentation / 完整中文文档: [README.zh-CN.md](README.zh-CN.md)
