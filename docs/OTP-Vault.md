# OTP Vault — Kế hoạch phát triển ứng dụng quản lý mã xác thực

**Trạng thái** · Kế hoạch gốc v0.1 đến v1.0. Xem [kết quả và giới hạn của bản RC](TESTING.md).
**Nền tảng** · Windows x64 và Linux x64  
**Công nghệ** · C# trên .NET 10 LTS, Avalonia UI, FluentTheme và SQLite

OTP Vault giúp người dùng lấy mã đăng nhập cho nhiều tài khoản từ một ứng dụng duy nhất, dùng chung cho mọi trình duyệt và hồ sơ người dùng. Sau khi thiết lập, người dùng có thể tìm tài khoản, sao chép mã rồi quay lại trình duyệt mà không cần cài extension.

**Mốc đầu tiên là v0.1.** Chạy ứng dụng trên Linux Cloud Desktop với dữ liệu giả để duyệt giao diện và đo độ mượt. Tất cả ô công việc bên dưới đều là hạng mục dự kiến. Các con số hiệu năng là mục tiêu cần đo.

## 1. Phạm vi v1.0

| Nhóm | Kết quả người dùng nhận được |
|---|---|
| Kho cá nhân | Tạo kho, mở khóa bằng mật khẩu chính, đổi mật khẩu, khóa thủ công và tự động |
| Tài khoản | Thêm, sửa, xóa có xác nhận, gắn nhóm, đánh dấu yêu thích, tìm kiếm và xem mục dùng gần đây |
| Mã xác thực | Tạo mã dùng một lần theo thời gian (TOTP), hiển thị thời gian còn lại và sao chép bằng một thao tác |
| Chuyển dữ liệu | Nhập khóa Base32, liên kết otpauth, ảnh QR và tệp hàng loạt. Xem trước, phát hiện trùng và báo lỗi theo dòng |
| Sao lưu | Tạo bản sao mã hóa và khôi phục sang máy khác bằng mật khẩu của bản sao |
| Truy cập nhanh | Tìm kiếm bằng bàn phím, cửa sổ thu gọn, khay hệ thống và phím tắt toàn cục trên môi trường hỗ trợ |
| Phân phối | Hai gói chạy độc lập cho Windows x64 và Linux x64, kèm hướng dẫn và kết quả kiểm thử |

Ứng dụng hoạt động ngoại tuyến. Dữ liệu nằm trên máy chạy ứng dụng. Cloud chỉ phục vụ phát triển và kiểm thử bằng tài khoản giả. Việc cài SDK, tải thư viện và đóng gói có thể cần mạng.

**Để sau v1.0** — HOTP theo bộ đếm, Windows Hello, đồng bộ nhiều thiết bị và tự động điền vào trình duyệt. Phiên bản đầu không lưu mật khẩu đăng nhập của các dịch vụ và không mở API cung cấp OTP.

## 2. Giao diện và thao tác

### Cửa sổ chính

Giao diện tiếng Việt, dùng FluentTheme với ba lựa chọn sáng, tối và theo hệ thống. Cột trái lọc nhóm. Vùng chính ưu tiên tên dịch vụ, tài khoản, mã OTP và nút sao chép. Các mã bên dưới chỉ dùng để minh họa.

```text
OTP Vault                                       Giao diện   Khóa
─────────────────────────────────────────────────────────────────
Tất cả       128  │  Tìm tài khoản…             Nhập   + Thêm
Yêu thích     12  │
Gần đây           │  Dịch vụ    Tài khoản           OTP      Còn
                  │  Google     an@example.org    482 913    24s
NHÓM              │  GitHub     dev@example.org   193 485    12s
Cá nhân       78  │  Microsoft  hoa@example.org   729 184    24s
Công việc     50  │
+ Tạo nhóm        │  Sao lưu     Khôi phục              Cài đặt
```

- **Lần đầu mở** — Chọn tạo kho mới hoặc khôi phục bản sao. Giải thích khả năng mất quyền truy cập nếu quên mật khẩu.
- **Kho đã khóa** — Chỉ hiện màn hình mở khóa. Ẩn tên tài khoản, nhóm, mã và lịch sử tìm kiếm.
- **Thêm tài khoản** — Nhập dịch vụ, định danh, khóa bí mật và nhóm. Thu gọn phần thuật toán, số chữ số và chu kỳ vào mục nâng cao.
- **Tìm kiếm** — Lọc theo tên dịch vụ, email, định danh hoặc ghi chú. Phân biệt kho trống với kết quả rỗng sau khi lọc.
- **Sao chép** — Hiển thị mã theo nhóm chữ số, sao chép chuỗi số liền nhau, giữ số 0 ở đầu. Cảnh báo khi còn dưới 5 giây.
- **Thao tác khác** — Menu từng dòng cho phép sửa, chuyển nhóm, đánh dấu yêu thích và xóa. Hỗ trợ bàn phím và chỉ báo tiêu điểm rõ ràng.

### Phím tắt mặc định đề xuất

| Phím | Tác vụ |
|---|---|
| Ctrl + Alt + A | Mở cửa sổ nhanh nếu hệ điều hành hỗ trợ và tổ hợp phím còn trống |
| Ctrl + F | Đưa tiêu điểm vào ô tìm kiếm |
| ↑ / ↓ | Di chuyển giữa các tài khoản |
| Enter | Sao chép mã hiện tại của hàng đã chọn. Tự ẩn nếu đang ở cửa sổ nhanh |
| Esc | Hủy hộp thoại hoặc đóng cửa sổ nhanh |
| Ctrl + N | Thêm tài khoản |
| Ctrl + L | Khóa kho ngay |
| Ctrl + Shift + Q | Chọn vùng quét QR khi có quyền chụp màn hình |

Khi kho đã khóa, phím mở nhanh phải đưa người dùng tới màn hình xác thực. Nếu phím tắt toàn cục bị trùng hoặc bị từ chối, cung cấp cách đổi phím và mở từ cửa sổ chính.

## 3. Kiến trúc kỹ thuật

| Thành phần | Lựa chọn | Trách nhiệm |
|---|---|---|
| Nền tảng | C# và .NET 10 LTS | Dùng chung mã nghiệp vụ giữa hai hệ điều hành |
| Giao diện | Avalonia UI và Avalonia.Themes.Fluent | Cửa sổ, điều khiển, màu sắc và bố cục |
| Trạng thái | MVVM với CommunityToolkit.Mvvm | Tách lệnh, trạng thái và kiểm tra đầu vào khỏi giao diện |
| Dữ liệu | Microsoft.Data.Sqlite | Giao dịch, phiên bản lược đồ và lưu bản ghi đã mã hóa |
| TOTP | Otp.NET | Sinh mã theo RFC 6238 với nguồn thời gian có thể thay thế khi kiểm thử |
| Bảo vệ dữ liệu | Argon2id và AES-256-GCM | Dẫn xuất khóa từ mật khẩu và mã hóa có xác thực |
| QR | ZXing.Net | Đọc ảnh QR cục bộ, kiểm tra nội dung trước khi nhập |
| Kiểm thử | xUnit | Kiểm thử nghiệp vụ, kho dữ liệu, chuyển đổi định dạng và hồi quy |

Chọn gói Argon2id được duy trì, có kiểm thử theo RFC 9106 và chạy được trên cả hai nền tảng. Chốt phiên bản sau khi thử khôi phục chéo. Khóa phiên bản SDK và gói NuGet trong kho mã nguồn để tái tạo bản build.

### Cấu trúc dự án dự kiến

```text
OtpVault/
├── OtpVault.slnx
├── global.json
├── Directory.Packages.props
├── src/
│   ├── OtpVault.Desktop/          # Views, ViewModels, Controls, Themes, Assets
│   ├── OtpVault.Core/             # Models, Interfaces, Services
│   ├── OtpVault.Infrastructure/   # Database, Security, ImportExport
│   └── OtpVault.Platforms/        # Windows, Linux, clipboard, phím tắt, khay hệ thống
├── tests/
│   ├── OtpVault.Core.Tests/
│   ├── OtpVault.Integration.Tests/
│   └── Fixtures/                  # Chỉ dùng dữ liệu giả và bộ mẫu công khai
├── scripts/
├── docs/
└── README.md
```

Core định nghĩa nghiệp vụ và các giao diện dịch vụ. Infrastructure và Platforms triển khai các giao diện đó. Desktop kết nối các thành phần khi khởi động. Không gọi trực tiếp SQLite hoặc API riêng của Windows trong ViewModel.

### Lưu trữ và hiệu năng

| Bảng dự kiến | Dữ liệu |
|---|---|
| vault_meta | Phiên bản định dạng, ID kho, muối và tham số Argon2id, khóa dữ liệu đã được bọc cùng nonce và thẻ xác thực |
| accounts | ID ngẫu nhiên, nonce, bản mã và thẻ xác thực. Nội dung mã hóa gồm khóa TOTP, tên, định danh, nhóm, thuật toán, số chữ số, chu kỳ, ghi chú, yêu thích và lần dùng gần nhất |
| groups | ID ngẫu nhiên, nonce, tên và thứ tự nhóm đã mã hóa, thẻ xác thực |
| settings | Chỉ lưu tùy chọn ít nhạy cảm như giao diện và kích thước cửa sổ |

- Mã hóa trường nhạy cảm trước khi ghi vào SQLite. Tệp vẫn có thể lộ kích thước, số bản ghi và cấu trúc bảng.
- Khi mở kho, tạo chỉ mục tìm kiếm trong RAM. Không ghi chỉ mục chứa thông tin tài khoản xuống đĩa. Hủy chỉ mục khi khóa.
- Chỉ dựng các hàng đang hiển thị. Dùng một bộ hẹn giờ chung, tính thời gian còn lại theo chu kỳ từng tài khoản. Tính lại OTP khi đổi chu kỳ hoặc khi sao chép.
- Dùng giao dịch cho nhập hàng loạt và nâng cấp lược đồ. Kiểm tra khả năng quay lại bản sao trước khi thay đổi định dạng kho.

## 4. Bảo mật và khôi phục

### Vòng đời kho

1. **Tạo kho.** Sinh khóa dữ liệu 256 bit và muối riêng bằng bộ sinh số ngẫu nhiên mật mã. Dùng Argon2id dẫn xuất khóa bảo vệ từ mật khẩu chính. Lưu tham số dẫn xuất cùng kho và đặt giới hạn tài nguyên khi đọc tệp ngoài.
2. **Bảo vệ khóa.** Dùng AES-256-GCM bọc khóa dữ liệu. Với mỗi lần mã hóa dưới cùng một khóa, dùng nonce 96 bit mới, duy nhất và thẻ xác thực 128 bit. Ràng buộc phiên bản, ID kho, loại và ID bản ghi bằng dữ liệu xác thực bổ sung.
3. **Mở khóa.** Kiểm tra thẻ xác thực trước khi sử dụng dữ liệu. Nếu mật khẩu sai hoặc tệp bị thay đổi, dừng mở kho, giữ nguyên tệp và báo lỗi có hướng dẫn.
4. **Đổi mật khẩu.** Xác thực lại, tạo muối mới và bọc lại khóa dữ liệu trong giao dịch. Kiểm tra mở lại thành công. Bản sao lưu cũ vẫn dùng mật khẩu tại thời điểm sao lưu.
5. **Khóa kho.** Mặc định tự khóa sau 5 phút không thao tác với ứng dụng. Khóa khi nhận tín hiệu khóa phiên hoặc ngủ máy. Kiểm tra lại thời gian trôi qua trước khi hiển thị khi máy hoạt động trở lại. Dừng bộ hẹn giờ OTP, ẩn dữ liệu và xóa bộ đệm nhạy cảm trong phạm vi nền tảng cho phép.

### Quy tắc bảo vệ người dùng

- Mặc định che khóa bí mật. Không ghi mật khẩu, OTP, khóa, liên kết otpauth hay nội dung QR vào nhật ký, báo lỗi, tệp tạm hoặc dữ liệu đo lường.
- Sau 15 giây, chỉ xóa clipboard nếu nội dung vẫn thuộc lần sao chép của ứng dụng. Dùng mã thế hệ clipboard nếu nền tảng hỗ trợ. Cảnh báo rằng trình quản lý lịch sử bên ngoài có thể đã lưu bản sao.
- Không tự động tải dữ liệu lên mạng. Không dùng khóa thật, ảnh QR thật hoặc bản sao cá nhân trong Cloud, Git, ảnh minh họa hay quy trình kiểm thử.
- Kho mã hóa giúp bảo vệ tệp bị sao chép khi kho đang khóa. Máy đã bị kiểm soát có thể làm lộ dữ liệu trong lúc sử dụng. Với tài khoản quan trọng, cân nhắc khóa bảo mật phần cứng hoặc thiết bị xác thực riêng.

### Sao lưu và khôi phục

1. Tạo ảnh chụp nhất quán của kho bằng API sao lưu SQLite. Bao gồm thông tin cần thiết để giải mã trên máy khác. Đề xuất phần mở rộng `.otpvault`.
2. Ghi sang tệp tạm đã mã hóa, kiểm tra tính toàn vẹn rồi đổi tên. Không xuất khóa dạng văn bản thuần trong luồng sao lưu mặc định.
3. Khi khôi phục, kiểm tra phiên bản, giới hạn kích thước, cấu trúc, thẻ xác thực và số lượng bản ghi trong vùng tách biệt. Mặc định tạo kho mới.
4. Kiểm tra mở lại và đối chiếu OTP tại cùng một mốc thời gian. Nếu thất bại, kho đang dùng phải còn nguyên vẹn.
5. Hướng dẫn giữ một bản sao ngoại tuyến và mã khôi phục do từng dịch vụ cấp ở nơi riêng. **Quên mật khẩu có thể khiến người dùng mất quyền truy cập kho.** Không có máy chủ đặt lại mật khẩu.

## 5. Nhập dữ liệu và chuyển từ Authenticator

| Đầu vào | Quy tắc xử lý |
|---|---|
| Base32 hoặc TXT | Cho phép nhập một khóa hoặc mỗi dòng một khóa. Kiểm tra cú pháp và yêu cầu bổ sung nhãn còn thiếu |
| Liên kết otpauth | Chỉ nhận loại TOTP trong v1.0. Đọc nhãn, dịch vụ, khóa, thuật toán, số chữ số và chu kỳ |
| CSV hoặc JSON | Công bố mẫu có phiên bản. Ánh xạ trường, kiểm tra từng mục và chỉ hiển thị dữ liệu đã che |
| QR | Đọc từ tệp ảnh, clipboard hoặc vùng màn hình được chọn. Không mở URL hay thực thi nội dung trong QR |
| Backup của extension | Xác minh định dạng và phiên bản bằng tệp giả trước khi công bố hỗ trợ. Báo rõ trường hợp mã hóa hoặc định dạng chưa đọc được |

**Thông số TOTP** — Hỗ trợ SHA-1, SHA-256, SHA-512 và mã 6 hoặc 8 chữ số. Khi nguồn thiếu thông số, dùng mặc định SHA-1, 6 chữ số và 30 giây. Nếu nguồn ghi rõ thông số chưa hỗ trợ, báo lỗi cho mục đó thay vì tự thay giá trị.

**Luồng nhập hàng loạt**

1. Đọc cục bộ và giới hạn dung lượng, số dòng, kích thước ảnh. Không ghi bản rõ trung gian.
2. Chuẩn hóa khóa, phát hiện khóa trùng trong tệp và trong kho đang mở. Tách trường hợp trùng tên nhưng khác khóa để người dùng xem xét.
3. Hiển thị số mục hợp lệ, trùng, lỗi và nguyên nhân theo dòng. Mặc định bỏ qua mục trùng. Cho phép hủy trước khi ghi.
4. Ghi các mục đã chọn trong một giao dịch. Hoàn tác toàn bộ giao dịch nếu ghi lỗi. Trả về số mục thực sự đã nhập.

**Chuyển khỏi extension trên máy cá nhân** — Giữ nguyên extension và mã khôi phục cho đến khi đối chiếu đủ tài khoản, kiểm tra mã qua hai chu kỳ và khôi phục thử bản sao mới. Ưu tiên bản xuất mã hóa. Xử lý tệp xuất chứa khóa ở chế độ cục bộ và loại bỏ bản tạm sau khi xác minh.

## 6. Lộ trình và tiêu chí nghiệm thu

Các phiên bản dưới đây là mốc bàn giao. Mỗi mốc cần có bản chạy thử hoặc kết quả kiểm thử tương ứng trước khi đánh dấu hoàn thành.

### v0.1 — Nguyên mẫu trên Linux Cloud

- [ ] Kiểm tra .NET 10 SDK, thư viện đồ họa và phiên desktop. Tạo solution, dự án, cấu hình Git và bộ kiểm thử.
- [ ] Dựng cửa sổ chính, thanh bên, danh sách, ô tìm kiếm, form thêm/sửa, menu và hai chế độ màu.
- [ ] Tạo dữ liệu giả, trạng thái trống và kịch bản nhập sai. Dùng bộ nhớ tạm, gắn nhãn rõ chế độ thử nghiệm.
- [ ] Chạy trên Cloud Desktop, kiểm tra bố cục khi đổi kích thước và chụp giao diện sáng/tối.

**Đạt khi** mở được ứng dụng trên Linux, tìm kiếm và lọc hoạt động, thêm/sửa dữ liệu giả được bằng bàn phím, chữ tiếng Việt hiển thị đúng và không có khóa thật.

### v0.2 — Kho mã hóa và sao lưu

- [ ] Tạo SQLite, quản lý phiên bản lược đồ, đặt mật khẩu, khóa, mở khóa và đổi mật khẩu.
- [ ] Cài đặt tự khóa và dọn dữ liệu khỏi giao diện. Thêm sao lưu và khôi phục sang kho mới.
- [ ] Kiểm thử mật khẩu sai, bản ghi bị sửa, bản sao thiếu dữ liệu và gián đoạn khi ghi.

**Đạt khi** dữ liệu thử tồn tại sau khi khởi động lại, không thấy chuỗi khóa mẫu trong SQLite và tệp nhật ký, tệp bị sửa bị từ chối và bản sao hợp lệ mở được trong hồ sơ sạch.

### v0.3 — Quản lý tài khoản và TOTP

- [ ] Kết nối giao diện với kho thật chứa dữ liệu giả. Hoàn thiện thêm, sửa, xóa, nhóm, yêu thích và tìm kiếm.
- [ ] Tạo TOTP, hiển thị đếm ngược, sao chép và dọn clipboard. Xử lý chuyển chu kỳ ngay lúc bấm sao chép.
- [ ] Viết kiểm thử theo RFC 6238, trường hợp số 0 ở đầu, đồng hồ thay đổi và máy vừa thức dậy.

**Đạt khi** toàn bộ mẫu RFC tương ứng đều khớp, mã sao chép còn đúng tại thời điểm thao tác và không xóa nội dung mới do người dùng sao chép sau đó.

### v0.4 — Nhập dữ liệu và QR

- [ ] Hoàn thiện nhập Base32, otpauth, TXT, CSV, JSON, QR từ tệp và clipboard.
- [ ] Tạo màn hình xem trước, phân loại trùng, báo lỗi từng dòng và hủy nhập.
- [ ] Tạo bản sao giả bằng extension Authenticator để kiểm tra từng định dạng cần hỗ trợ. Ghi lại phiên bản đã xác minh.

**Đạt khi** nhập tệp hỗn hợp cho đúng số mục đã chọn, nhập lại không tạo bản trùng ngoài ý muốn và lỗi giữa chừng không làm mất dữ liệu cũ. Công bố danh sách định dạng đã kiểm chứng.

### v0.5 — Truy cập nhanh và tích hợp hệ điều hành

- [ ] Thêm cửa sổ nhanh, khay hệ thống, phím tắt có thể thay đổi và tùy chọn chạy khi đăng nhập.
- [ ] Thêm quét QR theo vùng được chọn. Xử lý quyền bị từ chối và các môi trường thiếu hỗ trợ.
- [ ] Kiểm tra khóa kho từ mọi cửa sổ, đóng xuống khay và thoát hẳn theo lựa chọn người dùng.

**Đạt khi** có thể tìm và sao chép mã bằng bàn phím. Khi khay hệ thống hoặc phím tắt không khả dụng, người dùng vẫn truy cập được ứng dụng và có thể thoát bình thường.

### v1.0 — Kiểm thử và phát hành

- [ ] Đo hiệu năng với 10.000 tài khoản giả. Ghi rõ CPU, RAM, hệ điều hành, phiên đồ họa và phiên bản bản dựng.
- [ ] Khôi phục chéo Windows → Linux và Linux → Windows. Đối chiếu dữ liệu cùng các mã tại thời điểm cố định.
- [ ] Kiểm tra trên Windows và Linux thực tế, kể cả khi ngắt mạng. Ghi rõ tính năng bị giới hạn theo từng môi trường.
- [ ] Rà soát phụ thuộc, giấy phép, lỗ hổng đã công bố và nguy cơ lộ dữ liệu. Khắc phục lỗi nghiêm trọng trước khi phát hành.
- [ ] Đóng gói, tạo mã kiểm tra SHA-256 và hướng dẫn cài đặt, sử dụng, sao lưu, khôi phục và cập nhật.

**Đạt khi** cả hai gói chạy được trên máy đích sạch có đủ thư viện hệ thống, kiểm thử quan trọng đều đạt, không còn lỗi đã biết gây mất dữ liệu hoặc làm lộ khóa. Mọi mục tiêu hiệu năng chưa đạt phải được ghi rõ trong báo cáo.

## 7. Kế hoạch kiểm thử đa nền tảng

| Tình huống | Windows x64 | Linux x64 |
|---|---|---|
| Chạy không có Internet | Thử trên hồ sơ người dùng mới | Thử trên máy sạch có đủ thư viện đồ họa |
| Khay hệ thống | Kiểm tra ẩn, mở lại và thoát | Nếu desktop thiếu khay, giữ đường mở lại qua thanh tác vụ |
| Phím tắt toàn cục | Kiểm tra đăng ký, xung đột và gỡ đăng ký | Kiểm tra riêng X11 và Wayland. Dùng cổng dịch vụ desktop nếu có, dự phòng bằng phím trong ứng dụng |
| Quét QR trên màn hình | Chọn vùng trên nhiều màn hình và mức DPI | Tôn trọng hộp thoại cấp quyền của desktop. Dự phòng bằng tệp hoặc clipboard |
| Khóa phiên và ngủ máy | Khóa, mở lại phiên, ngủ và đánh thức | Kiểm tra tín hiệu phiên trên desktop được hỗ trợ. Xác nhận cơ chế tự khóa theo thời gian |
| Di chuyển kho | Mở bản sao do Linux tạo | Mở bản sao do Windows tạo |

**Ranh giới kiểm thử trên Cloud** — Linux Cloud cho phép chạy giao diện Linux khi có phiên đồ họa. Có thể tạo gói Windows từ Linux nếu có đủ phụ thuộc. Vẫn cần chạy tệp EXE trong phiên Windows để kiểm tra giao diện, clipboard, DPI, phím tắt và khay hệ thống.

### Mục tiêu hiệu năng

Đo bản Release, tắt trình gỡ lỗi, dùng cùng bộ 10.000 tài khoản giả trên hai hệ điều hành. Ghi kết quả riêng cho từng máy. Không dựa vào số đo của một phiên Cloud để kết luận về mọi thiết bị.

| Chỉ số | Mục tiêu đề xuất | Cách đo |
|---|---|---|
| RAM chạy nền | Dưới 100 MiB | Đợi 60 giây sau khi thu gọn. Ghi working set trên Windows và RSS trên Linux, tách kho khóa và mở |
| CPU khi nghỉ | Dưới 1% | Lấy trung bình trong 60 giây, ghi quy ước tính theo toàn bộ CPU |
| Khởi động | Dưới 2 giây | Từ khi chạy tiến trình tới khi màn hình mở khóa nhận nhập liệu. Báo cáo khởi động lạnh và ấm riêng |
| Tìm kiếm | P95 dưới 100 ms | Chạy tối thiểu 100 truy vấn khi kho mở. Đo từ lần nhập cuối tới khi hàng kết quả đầu tiên hiển thị |
| Khả năng quản lý | 10.000 tài khoản | Kiểm tra cuộn, tìm, lọc, thêm, sửa, sao lưu và khôi phục đủ 10.000 mục |

Đo riêng thời gian mở khóa và mức RAM cực đại khi chạy Argon2id. Không giảm tham số bảo mật chỉ để đạt chỉ tiêu RAM lúc nghỉ.

## 8. Lệnh dự kiến cho phát triển và đóng gói

Các lệnh dưới đây dùng tại thư mục gốc **sau khi đã tạo solution và các dự án ở v0.1**. Cần .NET 10 SDK. Chạy giao diện Linux trong phiên desktop có màn hình. Lệnh phát hành tạo thư mục chứa ứng dụng và các phụ thuộc .NET, chưa tạo trình cài đặt.

```bash
# Kiểm tra SDK, tải gói, biên dịch và kiểm thử
dotnet --info
dotnet restore OtpVault.slnx
dotnet build OtpVault.slnx -c Release --no-restore
dotnet test OtpVault.slnx -c Release --no-build

# Chạy thử ứng dụng
dotnet run --project src/OtpVault.Desktop -c Release --no-build

# Xuất hai bản tự chứa .NET runtime
dotnet publish src/OtpVault.Desktop -c Release -r linux-x64 --self-contained true -o artifacts/linux-x64
dotnet publish src/OtpVault.Desktop -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

Bản Windows dự kiến đóng gói ZIP chứa `OtpVault.Desktop.exe` và các tệp đi kèm. Bản Linux dự kiến dùng `.tar.gz` giữ quyền thực thi. Có thể bổ sung AppImage hoặc `.deb` sau khi xác minh phụ thuộc. Tách thư mục dữ liệu người dùng khỏi thư mục chương trình để cập nhật không ghi đè kho.

## 9. Danh sách bàn giao v1.0

- [ ] Mã nguồn, tệp khóa phụ thuộc, hướng dẫn dựng lại và bộ kiểm thử bằng dữ liệu giả.
- [ ] Gói Windows x64 và Linux x64 kèm SHA-256, phiên bản và danh sách hệ điều hành đã thử.
- [ ] Tài liệu tiếng Việt về tạo kho, thêm tài khoản, phím tắt và chuyển dữ liệu từ extension.
- [ ] Hướng dẫn phục hồi khi đổi máy, quên mật khẩu, đồng hồ sai hoặc bản sao hỏng.
- [ ] Báo cáo kiểm thử chức năng, bảo mật và hiệu năng. Nêu rõ các mục chưa kiểm tra cùng giới hạn còn lại.

## 10. Tài liệu tham chiếu

- [Microsoft .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) và [hướng dẫn xuất bản ứng dụng .NET](https://learn.microsoft.com/dotnet/core/deploying/)
- [Tài liệu Avalonia UI](https://docs.avaloniaui.net/) và [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/)
- [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/) và [SQLite Online Backup API](https://www.sqlite.org/backup.html)
- [RFC 6238 về TOTP và bộ mẫu kiểm thử](https://www.rfc-editor.org/rfc/rfc6238#appendix-B), [Otp.NET](https://github.com/kspearrin/Otp.NET) và [ZXing.Net](https://github.com/micjahn/ZXing.Net)
- [RFC 9106 về Argon2](https://www.rfc-editor.org/rfc/rfc9106) và [AesGcm trong .NET](https://learn.microsoft.com/dotnet/api/system.security.cryptography.aesgcm)
- [Mã nguồn Authenticator](https://github.com/Authenticator-Extension/Authenticator) và [tiện ích trên Chrome Web Store](https://chromewebstore.google.com/detail/authenticator/bhghoamapcdpbohphigoooaddinpkbai?hl=en)
