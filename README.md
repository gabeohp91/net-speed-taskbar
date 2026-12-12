<p align="center"><img src="docs/icon.png" width="96" alt="icon"></p>

# Tốc độ mạng (Net Speed Taskbar)

**Tốc độ mạng hiện thẳng trên taskbar Windows 11, cạnh nút mở rộng ^**

<p align="center"><img src="docs/taskbar.png" width="215" alt="taskbar"></p>

Một phiên bản rút gọn của phần hiển thị trên taskbar của [TrafficMonitor](https://github.com/zhongyang219/TrafficMonitor): một tệp exe nhỏ, không cần cài, không phụ thuộc gì.

**Tiếng Việt** · [English](#english)

## Tính năng

- Tốc độ tải lên ↑ và tải xuống ↓ vẽ thẳng trên taskbar, sát bên trái nút ^. Chữ tự dời theo khay hệ thống khi thêm/bớt icon, ẩn theo taskbar khi xem toàn màn hình, tự gắn lại khi Explorer khởi động lại.
- **Nhấp một lần**: bảng theo dõi gồm tốc độ hiện tại, đồ thị 60 lần đo, tổng lưu lượng từ lúc mở và tốc độ cao nhất.
- **Nhấp đúp**: cửa sổ Tuỳ chỉnh, đổi là áp dụng ngay, có ô xem trước: một hay hai dòng, thứ tự dòng, nhãn, phông chữ, màu (theo taskbar hoặc tự chọn), căn chữ, khoảng cách tới nút ^, byte hay bit, card mạng, chu kỳ cập nhật (0,5 đến 5 giây), khởi động cùng Windows.
- **Chuột phải**: menu nhanh (bảng theo dõi, tuỳ chỉnh, đơn vị, card mạng, khởi động cùng Windows, thoát).
- Hợp cả taskbar sáng lẫn tối, nét ở mọi mức thu phóng màn hình. Tốn khoảng 0,5% một nhân CPU và ~35 MB RAM.

| Bảng theo dõi | Cửa sổ tuỳ chỉnh |
|---|---|
| <img src="docs/dashboard.png" width="340" alt="bảng theo dõi"> | <img src="docs/settings.png" width="340" alt="tuỳ chỉnh"> |

## Tải và chạy

1. Tải `TocDoMang-<phiên bản>.exe` ở mục [Releases](../../releases).
2. Đặt vào thư mục tuỳ ý (ví dụ `C:\Tools\TocDoMang\`) rồi chạy. Tốc độ hiện ngay trên taskbar.
3. Tuỳ chọn: nhấp đúp vào chữ tốc độ, tick **Khởi động cùng Windows**.

Tệp exe chưa ký số nên lần đầu Windows SmartScreen có thể cảnh báo ("More info" → "Run anyway").
Cần Windows 10/11 có .NET Framework 4.x (có sẵn). Thiết kế cho taskbar Windows 11.

Cài đặt lưu ở `HKCU\Software\TocDoMang`; khởi động cùng Windows dùng `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\TocDoMang`. Gỡ: bỏ tick khởi động cùng Windows, thoát app, xoá tệp exe (và khoá registry trên nếu muốn).

## Dựng từ mã nguồn

Không cần cài SDK: `build.cmd` dùng trình biên dịch C# có sẵn trong Windows (`csc.exe`, .NET Framework 4.x, C# 5).

```bat
build.cmd                 :: -> TocDoMang.exe cạnh mã nguồn
build.cmd D:\out\App.exe  :: hoặc đường dẫn xuất tuỳ ý
```

`TocDoMang.exe --tu-kiem <thư mục>` vẽ chữ taskbar, bảng theo dõi và cửa sổ tuỳ chỉnh ra tệp PNG (tự kiểm, không để lại gì trên màn hình). Icon được vẽ bằng `tools/ve_icon.py` (Python + Pillow).

## Cách hoạt động

App tạo một cửa sổ con trong suốt (layered child window) bên trong cửa sổ taskbar (`Shell_TrayWnd`), đặt ngay trước vùng thông báo (`TrayNotifyWnd`, bắt đầu từ nút ^), và vẽ chữ với độ trong suốt từng điểm ảnh. Tốc độ lấy từ bộ đếm của các card mạng có cổng mặc định (`NetworkInterface.GetIPStatistics`), đo ở luồng nền. Nếu không gắn được vào taskbar, app hiện tạm một icon khay có số tốc độ.

Giới hạn đã biết: khi bật VPN, lưu lượng có thể bị đếm hai lần (card VPN + card thật). Chọn một card cụ thể trong Tuỳ chỉnh để tránh.

Giấy phép: [MIT](LICENSE)

---

# English

[Tiếng Việt](#tốc-độ-mạng-net-speed-taskbar) · **English**

**Network speed right on the Windows 11 taskbar, next to the tray chevron ^**

A tiny take on the taskbar view of [TrafficMonitor](https://github.com/zhongyang219/TrafficMonitor): one small exe, no install, no dependencies.

## Features

- Upload ↑ and download ↓ speed drawn directly on the taskbar, just left of the tray chevron. It follows the tray when icons are added or removed, hides with the taskbar in full-screen apps, and re-attaches itself if Explorer restarts.
- **Single click**: dashboard with current speed, a 60-sample graph, totals since start and peak speed.
- **Double click**: settings window, applied live with a preview: one or two lines, line order, labels, font, colours (follow the taskbar theme or pick your own), alignment, distance to the chevron, bytes or bits, network adapter, update interval (0.5 to 5 s), start with Windows.
- **Right click**: quick menu (dashboard, settings, unit, adapter, start with Windows, exit).
- Light and dark taskbar, sharp at any display scaling. Uses about 0.5 % of one CPU core and ~35 MB of RAM.

| Dashboard | Settings |
|---|---|
| <img src="docs/dashboard.png" width="340" alt="dashboard"> | <img src="docs/settings.png" width="340" alt="settings"> |

## Download and run

1. Download `TocDoMang-<version>.exe` from [Releases](../../releases).
2. Put it in any folder you like (for example `C:\Tools\TocDoMang\`) and run it. The speed appears on the taskbar.
3. Optional: double click the speed, tick **Start with Windows**.

The exe is not code-signed, so Windows SmartScreen may warn the first time ("More info" → "Run anyway").
Requires Windows 10/11 with .NET Framework 4.x (built in). Designed for the Windows 11 taskbar.

Settings live in `HKCU\Software\TocDoMang`; start with Windows uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\TocDoMang`. To uninstall: untick start with Windows, exit, delete the exe (and that registry key if you want).

## Build from source

No SDK needed: `build.cmd` uses the C# compiler that ships with Windows (`csc.exe`, .NET Framework 4.x, C# 5).

```bat
build.cmd                 :: -> TocDoMang.exe next to the source
build.cmd D:\out\App.exe  :: or any output path
```

`TocDoMang.exe --tu-kiem <folder>` renders the taskbar text, dashboard and settings window to PNG files (self-test, nothing stays on screen). The icon is drawn by `tools/ve_icon.py` (Python + Pillow).

## How it works

The app creates a transparent layered child window inside the taskbar window (`Shell_TrayWnd`), placed right before the notification area (`TrayNotifyWnd`, which starts at the chevron), and draws the text with per-pixel alpha. Speeds come from the interface counters (`NetworkInterface.GetIPStatistics`) of the adapters that have a default gateway, sampled on a background thread. If the taskbar cannot be used, a tray icon with the speed is shown instead.

Known limit: with a VPN, traffic may be counted twice (VPN adapter + physical adapter). Pick one adapter in the settings to avoid that.

License: [MIT](LICENSE)
