# OTP Vault 1.0.0-rc.2 — Kiểm thử và giới hạn

## Phạm vi xác minh

Ứng dụng đang ở giai đoạn **ứng viên phát hành**. Bộ kiểm thử tự động sử dụng khóa ngẫu nhiên và dữ liệu công khai từ RFC 6238. Chưa dùng dữ liệu cá nhân. Kiểm tra trạng thái và commit của gói tải về tại [GitHub Actions](https://github.com/shintrinh/AuthenticationApp/actions/workflows/desktop.yml).

| Hạng mục | Kết quả |
|---|---|
| Kiểm thử cục bộ Release | 14/14 đạt trên Linux Cloud, gồm 7 kiểm thử Core và 7 kiểm thử tích hợp |
| Mã TOTP | Khớp cả 18 mẫu RFC 6238 cho ba thuật toán, kể cả mã có số 0 ở đầu |
| Nhập | Đã thử Base32, URI, CSV có dấu phẩy trong tên, JSON, khóa trùng, tham số trùng, từ chối HOTP và dữ liệu mã hóa riêng. Đọc QR TOTP do bộ kiểm thử tạo |
| Kho | Tạo và mở lại, đổi mật khẩu, từ chối mật khẩu sai, kiểm tra thay đổi hoặc xóa bản ghi, ngăn ghi đè bản sao, xử lý hai phiên ghi xung đột |
| Giao diện Avalonia | Tạo kho, thêm tài khoản, sao chép liên tiếp, tìm kiếm, khóa bằng Ctrl+L, giữ nội dung clipboard mới và mở lại kho trong môi trường headless |
| Chạy gói desktop | [Hai runner Windows và Linux](https://github.com/shintrinh/AuthenticationApp/actions/runs/50217570951) đã chạy bản tự chứa với --smoke và lưu ảnh sáng/tối |
| Chuyển máy | Cùng lượt chạy đã tạo hai bản sao mẫu trên hai hệ điều hành, tải sang runner đối diện và xác minh tài khoản, nhóm tiếng Việt cùng mã TOTP ở mốc 59 giây |

Mỗi lần CI chạy lại sẽ kiểm tra cả hai chiều. Công việc phát hành chỉ chạy trên thẻ ứng viên khi kiểm thử chuyển kho đã thành công. Tệp mẫu được chuyển giữa các runner chỉ chứa khóa công khai từ RFC.

## Số liệu từ Cloud

Máy Linux Debian 13 x64, Xvfb, AMD EPYC 9V74, hạn mức 4 CPU và 16 GiB RAM. SDK 10.0.405, runtime 10.0.16, cấu hình Release. Số liệu lấy từ các lần chạy trong quá trình phát triển, chưa phải cam kết hiệu năng trên máy đích.

| Phép đo | Kết quả quan sát |
|---|---|
| Lưu 10.000 tài khoản sinh ngẫu nhiên | 337 ms trong một lần chạy |
| Khôi phục sang kho mới và xác minh | 1,467 giây, đủ 10.000 tài khoản và nội dung trùng khớp |
| Lọc 100 truy vấn, 10.000 tài khoản | P95 0,87 ms ở ViewModel, chưa tính thời gian vẽ |
| RAM ở màn hình tạo kho, chưa nhập dữ liệu | Xấp xỉ 93 MiB RSS sau 60 giây khi dùng bộ dựng hình phần mềm X11 |
| CPU ở cùng màn hình | Khoảng 0,98% của một lõi, lấy chênh lệch thời gian CPU trong 60 giây |

Các phép đo này chưa đủ xác nhận mọi mục tiêu hiệu năng trong [kế hoạch ban đầu](OTP-Vault.md). Phải đo riêng lúc mở kho lớn, thu nhỏ ứng dụng, thời gian hiển thị kết quả và khởi động lạnh trên máy đích. Argon2id dùng thêm bộ nhớ lúc xác thực.

## Cách chạy lại

```bash
dotnet restore --locked-mode
dotnet test -c Release --no-restore --logger "console;verbosity=detailed"
dotnet list OtpVault.slnx package --vulnerable --include-transitive --no-restore
dotnet run --project src/OtpVault.Desktop -c Release -- --smoke
```

Lệnh cuối cần phiên đồ họa. Trên Linux có thể dùng `xvfb-run -a` trước lệnh. Chế độ smoke chỉ dùng dữ liệu giả, ghi hai ảnh vào thư mục hiện tại rồi thoát. Không đưa ảnh chụp tài khoản thật vào repo.

## Điều kiện còn lại trước bản ổn định

- [ ] Kiểm tra khay hệ thống, tự khởi động, chuyển phiên, tạm ngủ, xung đột phím tắt, dọn clipboard sau 15 giây và màn hình nhiều DPI trên máy người dùng.
- [ ] Kiểm tra tệp sao lưu bằng tài khoản thử nghiệm do từng phiên bản extension xuất. Chưa hỗ trợ mở tệp mã hóa riêng của extension.
- [ ] Kiểm tra khi mất nguồn, đĩa đầy, tệp lớn, thay đổi đồng hồ và chạy ngoại tuyến trên máy sạch. Đo lại cả RAM và CPU với kho đã mở.
- [ ] Rà soát độc lập mật mã, đóng gói, thư viện và chữ ký ứng dụng. Quét NuGet trong Cloud không phát hiện cảnh báo đã biết sau khi nâng SQLitePCLRaw lên 2.1.14. Kết quả này không thay thế kiểm toán.

## Khác biệt nền tảng và thiết kế

- Windows dùng RegisterHotKey, công cụ cắt vùng hệ thống và khay thông báo. Linux X11 dùng XCB để đăng ký một tổ hợp phím. Trên Wayland phím tắt toàn cục bị tắt, dùng nút **Thu gọn**. Linux cần trình quản lý khay tương thích và D-Bus để nhận tín hiệu khóa phiên.
- Quét vùng dùng công cụ chụp màn hình của Windows, GNOME Screenshot hoặc Spectacle. Sau khi chọn vùng, nhấn **QR từ clipboard**. Cũng có thể nhập ảnh từ tệp. Không tự đọc ảnh nền hoặc tải ảnh lên mạng.
- Tên nhóm nằm trong mục lục mã hóa của SQLite. Thiết lập giao diện, phím tắt và tên tệp kho nằm trong settings.json. Chưa triển khai di chuyển giữa nhiều phiên bản lược đồ.
- Phiên bản đầu chỉ hỗ trợ TOTP. Không cấp quyền truy cập từ xa, không đồng bộ đám mây và không tự điền vào trình duyệt.

### Trường hợp hồi quy trong cửa sổ nhanh

Lần chạy RC1 với 10.000 tài khoản giả trên X11 phát hiện lỗi khi Avalonia tạm thời truyền hàng rỗng lúc lọc danh sách. Đã hủy phát hành RC1. RC2 xử lý hàng rỗng cho cả tài khoản và danh sách xem trước khi nhập. Đã thử lại trên Xvfb bằng thao tác Ctrl + Alt + A, nhập tên để lọc 10.000 dòng còn một dòng rồi khóa bằng Ctrl + L. [Ảnh kết quả bằng dữ liệu giả](images/quick.png).

Giao diện đang hiển thị 10.000 mục có thể dùng hơn 100 MiB. Ở bản RC1, RSS quan sát được sau 60 giây là 162 MiB khi mở kho. Đây là phép đo khác với mục tiêu khi chạy nền. RC2 ngừng cập nhật các mã trên giao diện khi thu nhỏ hoặc ẩn cửa sổ.
