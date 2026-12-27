# Taskbar Pulse

App nhỏ cho Windows 11, hiện CPU, RAM và pin của chuột, bàn phím, tai nghe không dây ngay trên taskbar.

![Widget trên taskbar](docs/widget.png)

## Tính năng

- Widget trên taskbar, nằm bên trái khay hệ thống. Taskbar hết chỗ thì tự ẩn, app vẫn dùng được từ icon khay.
- Chữ tự đổi đen hoặc trắng theo màu phía sau, dùng được với taskbar trong suốt.
- Bấm vào widget hoặc icon khay để xem bảng chi tiết từng thiết bị.
- Báo khi pin xuống dưới 20% (chỉnh được từ 5% đến 95%), mỗi lần tụt chỉ báo một lần.
- Thiết bị ngắt kết nối thì hiện mờ kèm mức pin cuối cùng. Không đọc được pin thì ghi rõ, không hiện số giả.
- Không cần quyền admin, không gửi dữ liệu ra ngoài.

## Thiết bị hỗ trợ

| Thiết bị | Ghi chú |
|---|---|
| Tai nghe Bluetooth | Hiện được nếu Windows có mức pin của tai nghe. Đã thử với Baseus Bowie E19 |
| Thiết bị Bluetooth LE | Cần có Battery Service chuẩn. Chưa thử trên thiết bị thật |
| AirPods | Thử nghiệm, sai số 10%, chưa xác nhận trên thiết bị thật. Mở nắp hộp ở gần máy |
| Chuột ATK VXE R1 SE+ | Qua dongle 2.4GHz `373B:133F`. Cắm dây vào máy tính (`373B:12DC`) cũng đọc được |
| Bàn phím AULA F75 | Qua dongle 2.4GHz `3554:FA09`. Khi cắm dây thì không đọc được % pin |

### Đang cần người thử

Các thiết bị dưới đây đã có code đọc pin, viết theo tài liệu của những dự án khác, nhưng **chưa thử trên thiết bị thật**. Tất cả đều qua dongle 2.4GHz, chưa hỗ trợ lúc cắm dây.

Khi thiết bị báo đang sạc, app hiện thêm tia sét cạnh biểu tượng của nó. Không phải thiết bị nào cũng báo được, ví dụ chuột Razer thì chưa.

| Hãng | Mẫu |
|---|---|
| Logitech | Chuột, bàn phím qua đầu thu Lightspeed, Unifying, Bolt. Mẫu cũ chỉ báo điện áp thì % là ước tính |
| Razer | Khoảng 35 mã, từ Atheris tới Viper V4 Pro |
| ATK, VXE, VGN | Các dongle khác ngoài `373B:133F` |
| ASUS | ROG Gladius III, Keris, Harpe Ace, Chakram, Spatha X, Pugio II, Strix Impact II, TUF/TX Mini (bản Wireless). Chưa hỗ trợ dongle ROG Omni |
| SteelSeries | Aerox 3, 5, 9 Wireless, Prime Wireless, Prime Mini Wireless |
| Corsair | Dark Core RGB Pro, Ironclaw, Harpoon Wireless, đầu thu Slipstream (thiết bị ghép đầu tiên) |
| HyperX | Pulsefire Haste Wireless, Pulsefire Dart |
| Glorious | Model O, O-, D, D- Wireless, Series One Pro, Series 2 Pro, Model O 2 Pro, D 2 Pro |
| LAMZU | Maya, Maya X, Tachi, Inca, Paro, Thorn, Atlantis, Orcus |
| Pulsar | X2 V3, X2 V3 eS, 8K Dongle Gen.2 |
| Rapoo | Dòng VT (VT0 đến VT9) |
| Attack Shark | X11, X8 Plus, R5 Ultra, R6, R8 |
| MCHOSE | A5, A7, L7, M7, K7 |
| WLmouse, G-Wolves, VAXEE, Arbiter Studio, CRDRAKO, LunaFury | Các mẫu trong [MouseCatalog.cs](src/TaskbarMonitor.Core/Hid/MouseCatalog.cs) |
| CHERRY XTRFY, HATOR, Edifier HECATE | Đầu thu 1K, Quasar 3 Pro, G3M Pro |

Nếu bạn có một trong các thiết bị này, hãy [báo kết quả](https://github.com/nhathao512/taskbar-pulse/issues/new?template=device-report.yml), kể cả khi đọc đúng. Trong app, vào **Cài đặt**, bấm **Sao chép thông tin chẩn đoán** rồi dán vào báo cáo.

App chỉ gửi lệnh đọc, và chỉ gửi tới thiết bị có trong danh sách. Hãng không có ở đây thì chưa hỗ trợ.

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

Giao thức pin được viết lại từ mô tả của các dự án: [atk-control](https://github.com/NasirA1991/atk-control), [atkctl](https://github.com/cobanov/atkctl), [AulaBattery](https://github.com/sherrys8/AulaBattery), [omarchy-aula-f75-battery](https://github.com/azapc/omarchy-aula-f75-battery), [OpenAula-F75](https://github.com/fried0onion/OpenAula-F75), [lamzu-battery](https://github.com/lavandiI/lamzu-battery), [Solaar](https://github.com/pwr-Solaar/Solaar), [openrazer](https://github.com/openrazer/openrazer), [AreYouLowBattery](https://github.com/ryan-mant/AreYouLowBattery), [BatteryTray](https://github.com/qu1ncky/BatteryTray), [battery-hub](https://github.com/battery-hub/battery-hub), [BatteryWidget](https://github.com/hitzjano/BatteryWidget), [mousebatt](https://github.com/ryanlewis/mousebatt), [steel-mouse](https://github.com/yurtemre7/steel-mouse), [MchoseBatteryTray](https://github.com/HifumiDaisuki01/MchoseBatteryTray), [rog-mouse-battery](https://github.com/BillyNeverDies/rog-mouse-battery), [attack-shark-x11-battery](https://github.com/tonythewizard/attack-shark-x11-battery), [furiousMAC/continuity](https://github.com/furiousMAC/continuity).
