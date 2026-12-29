# 外设电量 · PeripheralBattery

在 Windows 任务栏看鼠标、键盘和耳机的电量。托盘数字显示已读到的最低电量，单击数字查看每台设备的状态。点击别处就会收起。

<img src="docs/quick.png" width="324" alt="托盘速览示例，包含预计剩余时间、续航学习中和充电中三种状态">

*示例使用模拟读数。*

## 快速开始

1. 从仓库的 **Releases** 下载 `PeripheralBattery-v1.3.0-Win64.zip`，右键选择「全部解压」。
2. 在解压目录双击 `BatteryPanel.exe`。仅运行此程序即可，无需安装。
3. 单击任务栏右下角的数字。找不到时，打开时钟旁的隐藏图标区。
4. 选择「详情」查看设备、刷新设置和耗电记录。按 F5 刷新，按 Esc 收起。右键托盘图标选择「退出」可结束程序。

测试环境为 Windows 11 x64 和 .NET Framework 4.8。应用未做代码签名。

## 电量与提醒

| 功能 | 工作方式 |
| --- | --- |
| 电量刷新 | 默认每分钟一次，可以切换为 2 分钟、5 分钟或手动刷新。 |
| 充电状态 | 设备报告正在充电时出现黄色闪电。「未读到」不会计作 0%。 |
| 低电量提醒 | 默认在 20% 或以下提醒一次。充电或回升到 20% 以上后重新启用下一次提醒。 |
| 游戏免打扰 | 默认开启。前台全屏时暂缓提醒，退出后等下一次刷新再判断。全屏视频也可能触发。 |
| 预计续航 | 根据近 30 天的放电速度估算。有效时间至少 1 小时，至少下降两次且累计下降 3 个百分点才显示。 |
| 耗电记录 | 在「详情 → 耗电记录」选择设备，查看今天、近 7 天或近 30 天的电量变化。 |
| 健康趋势 | 比较从 95% 或以上开始，消耗前 20 个百分点所用的时间。近 180 天内最多显示 6 次，结果受使用强度和休眠影响，无法测量电池实际容量。 |

<details>
<summary>查看健康趋势示例</summary>

<img src="docs/health.png" width="456" alt="多次放电时长对比及本轮进度，使用模拟数据">

</details>

## 支持的设备

- 支持 Windows 提供电量信息的已连接蓝牙设备，以及部分提供标准电池服务的已配对低功耗蓝牙设备。
- 支持罗技 PRO X Wireless 鼠标的 LIGHTSPEED 接收器及有线模式、HyperX Cloud III Wireless 耳机接收器。
- 可尝试读取 FA09 无线键盘接收器。若设备未提供电量，请先唤醒再刷新。2.4 GHz 接收器的支持情况取决于具体型号和固件。

## 登录后静默运行

给 `BatteryPanel.exe` 创建快捷方式，在快捷方式「目标」末尾的引号外加空格和 `--tray`。按 Win + R，输入 `shell:startup`，将快捷方式放入打开的目录。移除这个快捷方式即可取消自启动。

## 本地数据

程序无需联网。设置和每天的电量记录保存在 `%LOCALAPPDATA%\PeripheralBattery` 下。记录包含时间、设备名称、本机设备标识摘要、电量、充电状态和读数是否连续。断线、程序重启或间隔超过 6 分钟时，不累计跨段电量变化。关闭程序后不会继续采样。

## 从源码编译

在 Windows 11 x64 上安装或启用 .NET Framework 4.8。项目使用 WPF、Windows 设备接口和系统自带的 64 位 C# 编译器。打开 PowerShell，在本仓库根目录执行以下命令。

```powershell
.\Source\Build.ps1
```

输出文件是 `Source\BatteryPanel.exe`。需要验证时，在仓库根目录执行以下命令。

```powershell
$check = Start-Process .\Source\BatteryPanel.exe -ArgumentList '--verify' -WorkingDirectory (Get-Location).Path -Wait -PassThru
Get-Content .\test.txt -Encoding UTF8
if ($check.ExitCode -ne 0) { throw '自测失败' }
```

自测会读取当前连接的设备，并在工作目录生成日志和界面预览。预览和日志可能含有本机设备名称与电量，请勿直接上传。这些文件已在 `.gitignore` 中排除。

## 接口参考

- [Microsoft BluetoothLEDevice](https://learn.microsoft.com/uwp/api/windows.devices.bluetooth.bluetoothledevice) 和 [GattCharacteristic](https://learn.microsoft.com/uwp/api/windows.devices.bluetooth.genericattributeprofile.gattcharacteristic)
- HaloBattery 的 [Logitech](https://github.com/HeyOkay/HaloBattery/blob/HEAD/src/HaloBattery.Core/Providers/Vendors/LogitechProvider.cs)、[HyperX](https://github.com/HeyOkay/HaloBattery/blob/HEAD/src/HaloBattery.Core/Providers/Vendors/HyperXCloud3Provider.cs) 和 [Bluetooth PnP](https://github.com/HeyOkay/HaloBattery/blob/HEAD/src/HaloBattery.Core/Providers/BluetoothPnpProvider.cs) 接口实现
- [Wireless Device Battery Monitor 的键盘接收器实现](https://github.com/ferloom/Wireless-Device-Battery-Monitor/blob/HEAD/src/drivers/aula.rs)
