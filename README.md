# TranHoaOS Studio v3.1

**TranHoaOS Studio** là trung tâm điều khiển & tối ưu hóa chuyên sâu cho **Windows 10/11 (x64)** với giao diện **Apple macOS / iOS Dark HIG**, nhẹ, chạy mượt không cần cài đặt thêm runtime bên ngoài.

## Tải xuống nhanh (1 chạm)

Truy cập mục **[Releases](https://github.com/hoaptdt2005-glitch/TranHoaOS-Studio/releases/latest)** để tải:
- **`TranHoaOS_Studio_Setup_v3.1.exe`** — Bộ cài đặt 1 file duy nhất (không cần Admin, tự tạo shortcut Desktop/Start Menu và khởi chạy 0 giây).
- **`TranHoaOS_Studio_Portable_v3.1.zip`** — Bản Portable giải nén chạy thẳng.

*(Nếu Windows SmartScreen hiển thị cảnh báo do file chưa ký số thương mại, chọn **More info → Run anyway**.)*

## Tính năng nổi bật

- **Tổng quan Bento Control Center**:
  - **Điều phối Hiệu năng Tự động (`PerformanceGovernor`)**: Thuật toán **ProBalance + Windows 11 EcoQoS**, tự ưu tiên cửa sổ đang dùng (`Foreground Boost`), tự nén RAM thích ứng khi tải `≥78%`, và **Luật hiệu năng theo từng ứng dụng `.exe` (`Per-App Priority Rules`)**.
  - **Gaming Mode (1s) & Anti-Cheat Safe**: Tắt nền động, ẩn tiện ích, bật Không làm phiền, nén RAM tức thì và hỗ trợ Clean UEFI Boot an toàn cho Vanguard / FACEIT.
- **Hình nền động 4K 144Hz (`LiteWall` + `mpv` D3D11)**:
  - Nội suy chuyển động mượt 144Hz (`display-resample` + `oversample`), đổi nền & âm lượng **0ms qua Named Pipe IPC** không nháy màn hình.
  - **Smart Occlusion Pause**: Tự tạm dừng (`0% GPU`) khi cửa sổ phóng to che kín Desktop hoặc vào game toàn màn hình.
  - Kho tải trực tuyến 7 nguồn (Archive.org 4K, Wallhaven, Konachan, NASA, Bing UHD) kèm bộ đệm 2 tầng RAM + Đĩa.
- **Giao diện & Màn hình**:
  - **Kho Con trỏ chuột Online** (RW-Designer + GitHub: Neon/RGB, Anime, Gaming, macOS, Bibata) tải & áp dụng tức thì, đổi cỡ trực tiếp `32/48/64/80px`.
  - **Sáng / Tối tự động theo giờ (`HH:MM`)** kèm tự bật **Bảo vệ mắt ánh sáng xanh** ban đêm & tự đổi **Hình nền Ngày / Đêm**.
  - Tiện ích kính mờ kéo thả trên Desktop (Đồng hồ iOS, RAM/CPU, Logo), điều chỉnh độ sáng WMI/DDC-CI.
- **Hiệu năng & Phần mềm chuyên sâu**:
  - Gỡ cài đặt phần mềm Win32/Store + quét rác `AppData` còn sót + **Gỡ vĩnh viễn Bloatware hệ thống** (bảo vệ thành phần lõi OS).
  - Quản lý **Dịch vụ nền Windows (Services)**, bật/tắt **Startup HKCU & HKLM**, **Tạo Điểm khôi phục Windows (`System Restore Point`)**, bảo trì dọn rác định kỳ 7 ngày và **Auto-Updater**.
- **100 Tinh chỉnh Windows 11**: Kèm giải thích tiếng Việt dễ hiểu, chấm **Điểm tối ưu tự động** và 3 gói tối ưu 1 chạm.

## Tự biên dịch từ mã nguồn

Yêu cầu: Windows 10/11 x64 (sử dụng sẵn .NET Framework 4.x `csc.exe`, không cần Visual Studio).

```powershell
# Biên dịch LiteWall
cd LiteWall
.\build.ps1

# Biên dịch TranHoaOS Studio
cd ..\TranHoaOSStudio
.\build_and_install.ps1
```
