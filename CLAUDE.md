# App hiển thị pin thiết bị không dây, CPU và RAM trên taskbar

App desktop Windows 11 cho chủ dự án và vài người bạn dùng, không thương mại.

## Cách làm việc với người dùng
- Người dùng là lập trình viên full-stack web/mobile, mới học C#/.NET và WPF, muốn vừa học vừa làm.
- Trả lời bằng tiếng Việt. Tên biến/hàm/class bằng tiếng Anh.
- Gặp khái niệm C#/WPF/Win32 mới: giải thích ngắn gọn nó là gì và vì sao dùng.
- Làm lần lượt từng giai đoạn. Xong mỗi giai đoạn thì DỪNG, chờ người dùng chạy thử.
- Chỉ commit sau khi người dùng xác nhận giai đoạn đó chạy tốt.
- Trước khi báo xong: build và chạy test. Phần nào chưa kiểm tra trên thiết bị thật thì nói rõ.

## Công nghệ
- C#, target .NET 10, WPF, MVVM đơn giản.
- Hạn chế thư viện ngoài. Muốn thêm thì nêu lý do và hỏi trước.
- Core: đọc pin, CPU, RAM; không phụ thuộc UI. App: WPF.
- Mỗi nguồn pin là một class triển khai `IBatteryProvider`.
- Có unit test cho logic trong Core.

## Quy tắc bắt buộc
- Không đọc được pin thì nói rõ, tuyệt đối không hiện số giả.
- Thiết bị ngắt kết nối: hiện mờ kèm mức pin cuối cùng, không coi là số hiện tại.
- HID 2.4GHz: chỉ gửi lệnh đọc pin đã được xác nhận qua tài liệu hoặc dự án khác. Không gửi lệnh đoán mò, không ghi cấu hình vào thiết bị.
- Không cần quyền admin, không gửi dữ liệu ra ngoài.
- Đọc pin mỗi 60 giây, CPU/RAM mỗi 1-2 giây, không làm đơ UI. Đo RAM và CPU của chính app rồi báo lại.
- Được tham khảo cách hoạt động của https://github.com/ferloom/Wireless-Device-Battery-Monitor nhưng KHÔNG chép code (GPL-3.0).

## Các giai đoạn
1. Console thử nghiệm: thiết bị Bluetooth có báo pin (tên, %, trạng thái kết nối) qua GATT Battery Service và thuộc tính pin Windows lưu; CPU/RAM mỗi giây; danh sách HID kèm VID/PID.
2. App khay hệ thống: icon mở bảng nhỏ (pin, CPU, RAM); thông báo khi pin dưới 20%, không lặp liên tục; cài đặt tự chạy cùng Windows, ngưỡng cảnh báo, thiết bị muốn hiện, lưu JSON trong %AppData%; chỉ chạy một phiên bản.
3. Taskbar: cửa sổ nhỏ trong suốt bên trái khay hệ thống (Windows 11 không còn DeskBand). Xử lý DPI, theme sáng/tối, Explorer khởi động lại, app toàn màn hình, taskbar tự ẩn. Không đủ chỗ hoặc không nhận ra bố cục thì quay về icon khay.
4. Chuột/tai nghe 2.4GHz: ban đầu chỉ cho thiết bị người dùng có; từ 2026-12-27 người dùng yêu cầu mở rộng sang các hãng chuột khác. Chưa có thiết bị thật để thử thì phải ghi rõ.
5. Đóng gói: .exe self-contained win-x64, kèm README ngắn cách cài và gỡ.

## Thiết bị cần hiển thị
Hiện đủ mọi thiết bị dưới đây, người dùng chọn ẩn/hiện từng cái. Chưa đọc được pin thì ghi rõ và bỏ qua, không đoán.

| Thiết bị | Kết nối | Nguồn pin |
|---|---|---|
| Baseus Bowie E19 | Bluetooth Classic | Thuộc tính pin Windows lưu |
| AirPods | Bluetooth | Gói quảng bá BLE (sai số 10%) |
| ATK VXE R1 SE+ | Dongle 2.4GHz `373B:133F`, hoặc có dây `373B:12DC` | `CompxBatteryProvider`, đã đọc được trên máy người dùng |
| AULA F75 | Dongle 2.4GHz `3554:FA09`, hoặc có dây `258A:010C` | `AulaBatteryProvider`: chỉ đọc được qua dongle; có dây thì ghi rõ không đọc được |

### Ghi chú giao thức pin
- ATK `373B:133F`: usage page `0xFF05`, report ID 8, 64 byte. Lệnh đọc pin là `0x07`, target 1. Nguồn (MIT): NasirA1991/atk-control và cobanov/atkctl, file docs/PROTOCOL.md.
- CẢNH BÁO: ở giao thức ATK cũ (usage page `0xFF02`), `0x07` là lệnh GHI EEPROM. Phải kiểm tra đúng VID/PID và usage page `0xFF05` trước khi gửi.
- ATK trạng thái sạc: lệnh đọc `0x0F` (1 = đang sạc). Cắm dây vào máy tính thì chuột hiện thành `373B:12DC` và target là 0 thay vì 1. Cả hai đường đã chạy trên máy người dùng.
- AULA F75 `3554:FA09`: usage page `0xFF02`, report `0x13`, 20 byte. Lệnh đọc pin là `0x4A`; `0x0A` là lệnh GHI, không được gửi. Nguồn: sherrys8/AulaBattery, azapc/omarchy-aula-f75-battery, fried0onion/OpenAula-F75. Không gửi lệnh nào tới cổng có dây `258A:010C`.
- Các hãng thêm sau, CHƯA thử trên thiết bị thật: CompX đời cũ (`0xFF02`, 17 byte, lệnh `0x04`), Logitech HID++ 2.0 (`LogitechBatteryReader`), Razer (feature report 91 byte, lệnh `0x07/0x80`). Chỉ hỏi thiết bị có trong danh sách mã của từng provider.
- openrazer và Solaar dùng GPL: chỉ tham khảo mô tả giao thức, không chép code.
- Các hãng còn lại nằm chung trong `MouseBatteryProvider`: `MouseCatalog` là danh sách mã dongle, `MouseProtocols` là lệnh và cách giải mã. Tất cả CHƯA thử trên thiết bị thật. Thêm hãng thì thêm vào hai file đó, kèm test; lệnh mới phải có ít nhất hai dự án độc lập xác nhận và phải thêm vào danh sách trong test `EveryRequest_IsInTheReviewedList`.
- Attack Shark X và Rapoo: chuột tự phát mức pin, app chỉ nghe, không gửi lệnh.
- Chưa làm: ROG Omni, Keychron, Endgame Gear, Finalmouse, ZOWIE, và mọi chuột khi cắm dây (trừ ATK VXE R1 SE+).

## Ghi chú khác
- Màu chữ widget chọn theo màu thật phía sau (`TextContrast`), không theo theme, vì taskbar có thể trong suốt.
- Thông tin chẩn đoán (`HidDiagnostics`) để người dùng dán lên issue công khai: không được chứa tên hay địa chỉ thiết bị Bluetooth, đường dẫn, số serial.

## Lệnh
- Build: `dotnet build -c Release`
- Test: `dotnet test -c Release`
- Chạy app khay: `dotnet run -c Release --project src/TaskbarMonitor.App`
- Đóng gói: `powershell -ExecutionPolicy Bypass -File scripts/publish.ps1`, kết quả ở `dist`. Phiên bản lấy từ `<Version>` trong csproj của App.
- CI: `.github/workflows/build.yml` build và test mỗi lần push. Phát hành: tăng `<Version>`, commit, push, chờ CI xanh rồi push tag `v<Version>`; GitHub tự đóng gói và tạo bản phát hành chính thức (Latest).
- Build báo file bị khóa: app hoặc console đang chạy, thoát trước rồi build lại.
- Chạy bản thử song song với bản đang dùng: đặt biến môi trường `TASKBARMONITOR_PROFILE=-test` (dữ liệu lưu riêng ở `%AppData%\TaskbarMonitor-test`).
- App lưu dữ liệu ở `%AppData%\TaskbarMonitor` (`settings.json`, `devices.json`).
- Chạy thử giai đoạn 1: `dotnet run -c Release --project src/TaskbarMonitor.ConsoleProbe` (thêm `-- --seconds 20` để tự dừng)
- Thư viện ngoài: chỉ xUnit và gói chạy test đi kèm, nằm trong project test.
