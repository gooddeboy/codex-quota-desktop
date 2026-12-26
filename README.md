# Codex 桌面账号管理器

Windows 上的非官方 Codex 多账号额度看板。集中查看各账号的 5 小时和每周剩余额度、重置时间及倒计时，每 5 分钟刷新一次，也可以手动刷新。切换账号需要正常退出桌面客户端。

[下载 Windows 版](https://github.com/gooddeboy/codex-quota-desktop/releases/latest) · [反馈问题](https://github.com/gooddeboy/codex-quota-desktop/issues)

## 开始使用

1. 从 Release 下载未签名的 `CodexDesktop.exe`，运行前可用下方命令核对 SHA-256。
2. 打开程序，确认「桌面默认」显示当前账号。点击「添加账号」，按官方登录流程授权自己的另一个账号。已使用上一版的用户可沿用原有账号目录。
3. 等待查询完成，选中目标邮箱，点击「切换到此账号」。保存工作并彻底退出桌面端（包括托盘）、Codex 终端及旧版看板。程序最多等待 3 分钟。
4. 切换后，原账号会移到所选行。程序尝试重新打开桌面版。**发送消息前请在头像菜单核对实际账号。** 如需切回，再次选择原邮箱并切换。若客户端仍显示旧账号，请停止使用并检查登录方式。

额度栏的「—」表示未取得对应数据。重置倒计时结束后，请刷新确认实际可用状态。会话过期需要重新登录。

## 兼容性和测试范围

面向 64 位 Windows、.NET Framework 4.8 和已安装 Codex 的 Windows 桌面环境。程序在 `%LOCALAPPDATA%\OpenAI\Codex\bin` 下查找官方 CLI，使用其 app-server 查询。启动入口为 `OpenAI.Codex_2p2nqsd0c76g0!App`。其他安装渠道、客户端更新或独立桌面登录机制可能导致不兼容。

已在开发机验证双账号识别，使用模拟文件测试交换、切回与中断恢复。尚未完成真实桌面账号切换的端到端验证。请先在无运行任务时试用。

## 登录缓存和隐私

- 仅适用于自己控制的可信账号和文件型登录缓存。切换时交换默认目录（通常为 `%USERPROFILE%\.codex`，也可能由 `CODEX_HOME` 指定）与 `%LOCALAPPDATA%\CodexQuotaBoard\profiles\编号` 下的 `auth.json`。不支持系统密钥环模式。其他共用默认登录的工具也会受到影响。
- 不迁移项目或会话目录。不同账号可能看到同一份本地历史，云端内容与工作区权限仍取决于账号。请勿跨越个人和组织的数据边界。
- 登录缓存应像密码一样保护。不要分享或提交 `auth.json`、`quota-swap.pending`、账号目录或带邮箱的截图。遇到中断请退出客户端后重新打开看板，若提示缓存冲突，请保留相关文件并停止切换。参阅 [Codex 官方认证说明](https://developers.openai.com/codex/auth)。
- 工具不会自动轮换账号，不改变服务额度。请遵守服务条款与组织政策。

## 校验和本地构建

在下载目录运行 PowerShell，将结果与同一 Release 的 `SHA256SUMS.txt` 对照。

```powershell
Get-FileHash .\CodexDesktop.exe -Algorithm SHA256
```

从源码构建时，在仓库根目录运行以下命令。脚本调用系统 .NET Framework C# 编译器，在 `dist` 目录生成程序和校验文件。

```powershell
.\build.ps1
```
