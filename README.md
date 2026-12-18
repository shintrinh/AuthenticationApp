# OTP Vault

[![Kiểm thử Windows và Linux](https://github.com/shintrinh/AuthenticationApp/actions/workflows/desktop.yml/badge.svg)](https://github.com/shintrinh/AuthenticationApp/actions/workflows/desktop.yml)

Ứng dụng tạo mã xác thực TOTP ngoại tuyến cho Windows và Linux x64. Một kho dùng chung cho các trình duyệt, hỗ trợ giao diện tiếng Việt, tìm kiếm bằng bàn phím và sao lưu có mật khẩu.

**Bản thử nghiệm 1.0.0-rc.1** · [Tải bản dựng](https://github.com/shintrinh/AuthenticationApp/releases) · [Kết quả kiểm thử](docs/TESTING.md) · [Kế hoạch](docs/OTP-Vault.md) · [Giao diện tối](docs/images/otp-vault-dark.png)

![Giao diện sáng của OTP Vault với tám tài khoản mẫu](docs/images/otp-vault.png)

## Chạy ứng dụng

1. Chọn đúng gói theo hệ điều hành trong **Releases**. Nếu dùng [GitHub Actions](https://github.com/shintrinh/AuthenticationApp/actions/workflows/desktop.yml), chọn một lần chạy thành công và giải nén tệp artifact bên ngoài trước.
2. So sánh SHA-256 của tệp nén với giá trị trong tệp kiểm tra tải kèm. Giải nén **toàn bộ** gói ứng dụng vào thư mục riêng. Bản tự chứa đã kèm .NET. Các gói thử nghiệm chưa có chữ ký phát hành.
3. Chạy bằng tài khoản thông thường. Thêm `--demo` để trải nghiệm bằng dữ liệu giả trong bộ nhớ. Trong chế độ này, thay đổi tài khoản sẽ mất khi thoát. Chỉ dùng dữ liệu giả khi thử.

**Windows x64** — Mở PowerShell tại thư mục đã tải.

```powershell
Get-FileHash .\OTP-Vault-win-x64.zip -Algorithm SHA256
Expand-Archive .\OTP-Vault-win-x64.zip -DestinationPath .\OTP-Vault
.\OTP-Vault\OtpVault.Desktop.exe --demo
```

**Linux x64** — Cần desktop X11 hoặc XWayland, glibc, libX11, libICE, libSM, libfontconfig, libxcb và phông hỗ trợ tiếng Việt.

```bash
sha256sum OTP-Vault-linux-x64.tar.gz
mkdir -p OTP-Vault
tar -xzf OTP-Vault-linux-x64.tar.gz -C OTP-Vault
./OTP-Vault/OtpVault.Desktop --demo
```

Để dùng kho cá nhân, chạy lại ứng dụng **không kèm** `--demo`. Bản thử nghiệm chưa qua kiểm toán bảo mật độc lập. Hãy thử trước với tài khoản phụ và giữ mã khôi phục do từng dịch vụ cấp.

## Sử dụng hằng ngày

- Chọn **Tạo kho cá nhân** và đặt mật khẩu 12–512 ký tự. Không có dịch vụ đặt lại mật khẩu. Đặt mật khẩu dài, riêng biệt và cất giữ an toàn.
- Chọn **Thêm tài khoản** để nhập khóa Base32 từ trang thiết lập 2FA của dịch vụ, tên và nhóm. Mục **Thông số TOTP** cho phép chọn SHA-1, SHA-256, SHA-512, 6 hoặc 8 chữ số và chu kỳ 5–3.600 giây. Mặc định là SHA-1, 6 chữ số, 30 giây.
- Chọn **Sao chép** để lấy mã không có khoảng trắng. Nhấn dấu sao để đánh dấu, nút ba chấm để sửa hoặc xóa. Xóa cần xác nhận. Chỉ có thể lấy lại mục đã xóa từ bản sao hoặc thiết lập lại ở dịch vụ.
- Chọn **Cài đặt** để đổi giao diện, thời gian tự khóa, phím mở nhanh hoặc mật khẩu. Tự khởi động và đóng xuống khay là lựa chọn của người dùng.
- Nếu mã sai, kiểm tra ngày giờ hệ thống, múi giờ, đồng bộ đồng hồ, tài khoản và thông số TOTP. Đợi chu kỳ tiếp theo nếu mã sắp hết hạn. Phiên bản này chưa hỗ trợ HOTP, Steam hoặc Google Authenticator Migration QR.

| Phím | Thao tác |
|---|---|
| Ctrl + Alt + A | Mở nhanh trên Windows và X11 khi đăng ký phím thành công. Có thể đổi sang O, V hoặc tắt |
| Ctrl + F / Ctrl + N | Tìm kiếm / thêm tài khoản |
| ↑, ↓ và Enter | Chọn và sao chép từ ô tìm kiếm |
| Ctrl + Shift + Q | Mở công cụ chọn vùng của hệ thống, sau đó chọn **QR từ clipboard** |
| Ctrl + L | Khóa kho |
| Esc | Hủy thao tác hoặc thu nhỏ cửa sổ nhanh |

## Nhập và chuyển tài khoản

**Nhập dữ liệu** hỗ trợ dán danh sách khóa, liên kết `otpauth://totp/`, ảnh PNG/JPEG, QR từ clipboard và các định dạng bên dưới. Tối đa 8 MiB mỗi tệp, 20.000 mục mỗi lượt. Xem trước, bỏ chọn mục không muốn thêm và xác nhận. Ứng dụng bỏ qua khóa trùng, cảnh báo khi tên trùng nhưng khóa khác. Mục TXT chỉ có khóa được đặt tên tự động, hãy sửa nhãn trước khi dùng.

| Định dạng | Nội dung |
|---|---|
| TXT | Mỗi dòng một khóa Base32 hoặc một liên kết TOTP |
| CSV | Hàng tiêu đề gồm `issuer,account,secret,algorithm,digits,period,group,notes`. Cần cột secret và tên tài khoản hoặc dịch vụ. Bỏ các cột tùy chọn nếu dùng giá trị mặc định |
| JSON | Mảng các đối tượng dùng tên trường như CSV hoặc đối tượng có từng bản ghi theo ID |
| Authenticator | Dữ liệu JSON dạng rõ có type là totp, trường secret, account, issuer và tùy chọn pinned. Kiểm thử bằng mẫu mô phỏng cấu trúc mã nguồn. Chưa xác minh tệp xuất của từng phiên bản tiện ích |

Chỉ nhập dữ liệu từ nguồn tin cậy trên máy cá nhân. Với Authenticator, giữ nguyên extension đến khi đối chiếu các mã qua hai chu kỳ và thử khôi phục. Nếu bản sao dùng mã hóa riêng của extension, ứng dụng sẽ báo chưa hỗ trợ. Không gửi tệp xuất, ảnh QR, khóa hay mật khẩu qua chat hoặc GitHub. Bảo vệ và xóa an toàn tệp tạm theo khả năng của thiết bị.

## Sao lưu, đổi máy và nâng cấp

1. Chọn **Sao lưu và khôi phục**, nhập mật khẩu kho và chọn một tên tệp mới. Bản sao `.otpvault` được xác minh trước khi lưu. Giữ bản sao ở nơi riêng an toàn.
2. Khi chuyển máy, mở **Khôi phục bản sao** ở màn hình khóa. Nhập mật khẩu tại thời điểm sao lưu. Thao tác tạo kho mới, giữ kho cũ. Dùng **Chọn kho khác** để chuyển lại trong thư mục dữ liệu.
3. Nếu khôi phục lỗi, giữ nguyên tệp nguồn. Thử bản sao cũ hơn và kiểm tra mật khẩu. Nếu quên mật khẩu và mất mọi bản sao có thể mở, dùng mã khôi phục của **từng dịch vụ** để thiết lập lại 2FA.
4. Khi nâng cấp, sao lưu và đóng ứng dụng hoàn toàn. Giải nén bản mới vào thư mục khác. Nếu đã bật khởi động cùng máy, tắt rồi bật lại tùy chọn sau khi di chuyển.

Dữ liệu mặc định nằm tại `%LOCALAPPDATA%\OtpVault` trên Windows hoặc `$XDG_DATA_HOME/OtpVault` trên Linux (thường là `~/.local/share/OtpVault`). Tệp chính là `main.otpvault`. Các kho khôi phục có tên riêng. Chỉ dùng chức năng sao lưu khi ứng dụng đang mở.

## Bảo vệ dữ liệu

Argon2id dùng 64 MiB, 3 vòng, 2 luồng và muối ngẫu nhiên 16 byte để dẫn xuất khóa bọc. AES-256-GCM bảo vệ khóa dữ liệu và từng bản ghi. Danh sách băm có xác thực phát hiện bản ghi bị thay đổi hoặc bị xóa. Tên nhóm nằm trong danh sách mã hóa. SQLite vẫn để lộ kích thước, cấu trúc, ID và số lượng bản ghi. Không có cơ chế phát hiện kẻ tấn công thay thế toàn bộ kho bằng phiên bản cũ hợp lệ.

Tự khóa sau 5 phút theo mặc định. Ứng dụng cố dọn OTP sau 15 giây nếu clipboard vẫn chứa mã vừa sao chép. Trình quản lý clipboard và đồng bộ hệ điều hành có thể giữ bản sao. Ảnh QR từ công cụ chụp màn hình cần được dọn thủ công. Dữ liệu khi mở kho có thể tồn tại trong bộ nhớ .NET. Mã hóa tệp không bảo vệ máy đã bị kiểm soát. Khi nghi lộ khóa, hãy tạo lại khóa 2FA tại dịch vụ liên quan. Đổi mật khẩu kho không thu hồi khóa đã bị lộ.

## Phát triển

Dùng .NET 10 SDK. Các dự án gồm Core, Infrastructure, Platforms và Desktop. Giao diện Avalonia FluentTheme dựng bằng C# với ViewModel cho danh sách và bộ lọc.

```bash
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run -c Release --project src/OtpVault.Desktop -- --demo
```

Xem [quy trình CI](.github/workflows/desktop.yml) để dựng gói và [báo cáo](docs/TESTING.md) để biết giới hạn nền tảng. Khi publish theo RID, SDK có thể thay đổi lockfile. Chạy lại `dotnet restore` cho solution trước khi commit. Không thêm kho, tệp xuất, dữ liệu cá nhân hoặc ảnh chụp tài khoản thật vào Git.
