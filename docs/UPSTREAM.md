# 上游与同步记录

## 当前基础

- 原项目与作者：[gwj0323/klang](https://github.com/gwj0323/klang)。
- 已同步上游版本：**2.8.4**（klang.net）。
- 上游提交：[`4ac308637b938bf0abef234eed1617ec88054e7c`](https://github.com/gwj0323/klang/commit/4ac308637b938bf0abef234eed1617ec88054e7c)。
- 本项目源码版本为 **2.8.4.3**。第四段用于独立维护修订，不改变上游版本的含义。
- 原始上游说明保留为 [UPSTREAM_README.md](UPSTREAM_README.md)，原始 LICENSE 与 Git 历史保留。

2026-12-22 复核上游 main 与 klang.net，两者仍指向 4ac3086。2.8.4.3 新增四个 XInput 槽位的手柄切歌支持。2.8.4.2 基于本地 2.8.4.1 修复动态队列快照、暂停时的请求取消以及重复预取。保留汽水 3.7.0 / 3.9.0 登录兼容、预览版数据隔离、私人 FM、热评、可选 AI 和 FH6 联动。

## 2.8.0.1 同步（2026-11-24）

- 上游已合并纯任务栏 PR #19，继续采用其轮询降频、停靠与窗口稳定性修复，不覆盖回旧实现。
- 同步 2.7.7 至 2.8.0 的 QQ 音乐、网易云 MV/动态封面、自定义封面、多选、托盘、双语歌词与网络边界修复。
- 汽水通过 SodaCloudSource 接入 ICloudSource，统一 CloudSource / CloudId 与快照恢复，保留独立侧栏；不出现在通用云端登录选择框。
- 沿用 Klang Soda 的应用标识、资料目录、安装 AppId、Node 打包与独立更新地址；安装/卸载只检测 Klang.Soda.exe。

## 独立功能的来源

- 任务栏改动来自 Bigcheese233 的两个独立提交：`9ddd1b9`、`38ba38f`，对应[纯任务栏 PR #19](https://github.com/gwj0323/klang/pull/19)。它们以 2.7.6 为基础，使用原生 UI Automation，未引入 WPF。
- 汽水功能取自此前的 `feat/taskbar-soda` 开发分支（`f32d282`）及本地 fix1 登录修复，再合入上述基础。
- 独立项目不向上游提交汽水接入。上游没有接收该部分功能；本项目自行承担它的兼容维护，不将自己的支持请求转给原作者。

## 同步时需保留的改动

| 范围 | 本项目差异 |
| --- | --- |
| 项目标识 | AppIdentity、Klang.Soda.exe、四段版本号、独立应用标识 |
| 安装与数据 | 独立 AppId、Klang Soda 安装目录、KlangSoda 资料目录和所有缓存目录 |
| 更新渠道 | UpdateService、关于页、安装脚本只指向 Bigcheese233/klang-soda |
| 播放与界面 | 汽水侧栏、MainWindow.Soda.cs、SodaCloudSource、SodaFeedQueue、Soda 服务和登录资源 |
| 任务栏 | 原生 COM 查询、透明窗口、停靠布局及设置入口 |
| 打包 | PreparePublish.ps1、随包 Node、相应许可证与完整源码归档 |
| 说明 | README、PRIVACY、RELEASE_NOTES、第三方归属与本目录 |

维护时先在独立工作分支拉取和本地合并，解决冲突后完成 Debug / Release 与桌面验证，再更新本文件的版本和提交号。不要整体覆盖 MainWindow、WindowHelpers、CrashReporter 等共享文件。

```powershell
# 本地同步示例；不自动创建提交，也不推送。
git fetch https://github.com/gwj0323/klang.git refs/heads/klang.net:refs/remotes/upstream/klang.net
git merge --no-commit --no-ff upstream/klang.net
```

合并后确认更新检查没有重新指向上游、缓存没有回到原版目录、分析子进程入口仍保留，以及 Node 打包步骤仍位于 WinUI 作业内。提交与上传应在查看具体差异和验证结果后单独确认。
