# Taskbar Pulse

App nhỏ cho Windows 11, hiện CPU, RAM và pin của chuột, bàn phím, tai nghe không dây ngay trên taskbar.

![Widget trên taskbar](docs/widget.png)

## Tính năng

- Widget trên taskbar, nằm bên trái khay hệ thống. Taskbar hết chỗ thì tự ẩn, app vẫn dùng được từ icon khay.
- Bấm vào widget hoặc icon khay để xem bảng chi tiết từng thiết bị.
- Báo khi pin xuống dưới 20% (chỉnh được từ 5% đến 50%), mỗi lần tụt chỉ báo một lần.
- Thiết bị ngắt kết nối thì hiện mờ kèm mức pin cuối cùng. Không đọc được pin thì ghi rõ, không hiện số giả.
- Không cần quyền admin, không gửi dữ liệu ra ngoài.

## Thiết bị hỗ trợ

| Thiết bị | Ghi chú |
|---|---|
| Tai nghe Bluetooth | Hiện được nếu Windows có mức pin của tai nghe. Đã thử với Baseus Bowie E19 |
| Thiết bị Bluetooth LE | Cần có Battery Service chuẩn. Chưa thử trên thiết bị thật |
| AirPods | Thử nghiệm, sai số 10%, chưa xác nhận trên thiết bị thật. Mở nắp hộp ở gần máy |
| Chuột ATK VXE R1 SE+ | Qua dongle 2.4GHz `373B:133F` |
| Chuột ATK, VXE, VGN, LAMZU khác | Qua dongle 2.4GHz có trong danh sách. **Chưa thử trên thiết bị thật** |
| Chuột, bàn phím Logitech | Qua đầu thu Lightspeed, Unifying, Bolt. **Chưa thử trên thiết bị thật** |
| Chuột Razer | Qua dongle 2.4GHz, khoảng 35 mã từ Atheris tới Viper V4 Pro. **Chưa thử trên thiết bị thật** |
| Bàn phím AULA F75 | Qua dongle 2.4GHz `3554:FA09`. Khi cắm dây thì không đọc được % pin |

Các hãng khác chưa được hỗ trợ, vì mỗi hãng dùng một cách báo pin riêng. Một số chuột Logitech đời cũ chỉ báo điện áp, app sẽ ghi rõ % là ước tính.

## Cài đặt

Cần Windows 11 64-bit. Không phải cài thêm .NET.

1. Tải file `TaskbarMonitor-...-win-x64.zip` và giải nén.
2. Chép `TaskbarMonitor.App.exe` vào một thư mục cố định, ví dụ `D:\Apps\TaskbarMonitor`.
3. Chạy file đó. Lần đầu Windows có thể báo "Windows protected your PC" vì app chưa có chữ ký số. Nếu bạn tin nguồn gửi file, bấm **More info** rồi **Run anyway**.
4. Muốn app tự chạy cùng Windows: bấm phải vào widget hoặc icon khay, chọn **Cài đặt**, bật **Tự chạy cùng Windows**.

Không thấy icon khay thì bấm mũi tên **^** ở góc phải taskbar.

## Cập nhật

Bấm phải vào icon khay, chọn **Thoát**, rồi chép đè file `.exe` mới vào đúng thư mục cũ. Cài đặt được giữ nguyên.

## Gỡ

1. Trong **Cài đặt**, tắt **Tự chạy cùng Windows**.
2. Bấm phải vào icon khay, chọn **Thoát**.
3. Xóa file `.exe` và thư mục `%AppData%\TaskbarMonitor`.

## Dành cho người phát triển

Cần .NET 10 SDK.

```powershell
dotnet build -c Release
dotnet test -c Release
dotnet run -c Release --project src/TaskbarMonitor.App
```

Đóng gói bản phát hành vào thư mục `dist`:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/publish.ps1
```

| Project | Vai trò |
|---|---|
| `TaskbarMonitor.Core` | Đọc pin, CPU, RAM và các logic không phụ thuộc giao diện |
| `TaskbarMonitor.App` | App WPF: widget, icon khay, bảng nhỏ, cài đặt |
| `TaskbarMonitor.ConsoleProbe` | In ra thiết bị và mã VID/PID, dùng khi muốn thêm thiết bị mới |

Để thêm một hãng mới, viết class triển khai `IBatteryProvider` rồi thêm vào danh sách trong `MonitorViewModel`. Chỉ gửi lệnh HID đã được xác nhận qua tài liệu hoặc dự án khác.

## Tham khảo

Giao thức pin được viết lại từ mô tả của các dự án: [atk-control](https://github.com/NasirA1991/atk-control), [atkctl](https://github.com/cobanov/atkctl), [AulaBattery](https://github.com/sherrys8/AulaBattery), [omarchy-aula-f75-battery](https://github.com/azapc/omarchy-aula-f75-battery), [OpenAula-F75](https://github.com/fried0onion/OpenAula-F75), [lamzu-battery](https://github.com/lavandiI/lamzu-battery), [Solaar](https://github.com/pwr-Solaar/Solaar), [openrazer](https://github.com/openrazer/openrazer), [AreYouLowBattery](https://github.com/ryan-mant/AreYouLowBattery), [furiousMAC/continuity](https://github.com/furiousMAC/continuity).
