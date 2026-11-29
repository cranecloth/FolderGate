# FolderGate

![FolderGate icon](Assets/FolderGate-icon.png)
![alt text](image.png)

A lightweight Windows tool that locks folders behind a master password. Single exe, no service, no network, no runtime dependencies.

轻量 Windows 文件夹加锁工具：主密码管理，单文件 exe，无需服务、不联网、无运行时依赖。

> Windows 11 / 10 (x64) · .NET Framework 4.8 (built in / 系统自带)

## Features / 功能

- Lock / unlock **only the selected folder** with an NTFS-REFS ACL deny rule, written through a low-level API that does not recurse into children / 只对选中的文件夹加解锁，使用低层 API 写 DACL，不递归处理子目录和文件
- Full unlock and temporary unlock (until screen lock, idle, or a chosen time) / 完全解锁与临时解锁
- Auto re-lock on screen lock, sleep, idle, or exit / 锁屏、休眠、空闲、退出时自动重锁
- Tray icon, global hotkey, Explorer context menu, and startup option / 托盘、全局热键、资源管理器右键菜单、开机自启
- PBKDF2 master password, one-time recovery code, and cooldown after 5 failed attempts / PBKDF2 主密码、一次性恢复码、5 次失败后冷却
- Modern minimal UI drawn with GDI+, custom multi-size folder-lock icon / GDI+ 现代简约界面，自定义多尺寸文件夹锁图标
- Non-blocking lock/unlock with in-progress status / 加解锁异步执行并显示进度

## Quick start / 快速开始

1. Run `FolderGate.exe`, set a master password, and save the recovery code.  
   运行 `FolderGate.exe`，设置主密码并抄写恢复码。
2. Add a folder with the button or by drag-and-drop, then click **Lock**.  
   用「添加文件夹」按钮或拖放添加文件夹，然后点「加锁」。
3. Click **Unlock** to access it; choose full unlock or a temporary mode.  
   点「解锁」访问，选择完全解锁或临时解锁。
4. Closing the window minimizes to tray; use the tray menu to lock all or exit.  
   关闭窗口会最小化到托盘；托盘菜单可一键全部锁定或退出。

> **Note / 注意**: Locking is not encryption, and only the selected folder itself is denied. Someone who knows an exact child path may still open child files (Windows skips directory traversal checks for users with `SeChangeNotifyPrivilege`). Use a Windows login password and `Win+L` when you leave.  
> 加锁不等于加密，而且只有选中的文件夹本身被拒绝。知道子文件完整路径的人仍可能直接打开子文件（Windows 对具备 `SeChangeNotifyPrivilege` 的用户会跳过目录遍历检查）。请给 Windows 账户设置登录密码，离开时用 `Win+L` 锁屏。

> **Performance / 性能**: New locks are effectively independent of file count (thousands of files take milliseconds) because Windows normally recurses the whole subtree on DACL writes; this app uses `SetFileSecurity` to avoid that.  
> Windows 默认写 DACL 时会递归整个子树，本程序改用 `SetFileSecurity` 绕过递归，因此新加锁基本与文件数量无关（数千文件也只需毫秒级）。

> **Upgrade note / 升级说明**: Folders locked by older versions still have inherited deny ACEs on their children; unlocking them once will clean those up and may take time.  
> 旧版本加锁的文件夹，子项上残留继承拒绝项；解锁一次即可清理，可能较慢。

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
