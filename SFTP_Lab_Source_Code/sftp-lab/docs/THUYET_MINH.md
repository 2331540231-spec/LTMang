# Thuyết minh đồ án: Giao thức SFTP và sản phẩm mô phỏng truyền tệp an toàn

## 1. Bài toán và mục tiêu

Truyền tệp qua mạng cần bảo đảm bí mật nội dung, toàn vẹn và xác thực các bên. Mục tiêu đồ án là giải thích SFTP, xây dựng bản mô phỏng trực quan và một client tương thích SSH/SFTP để thực hành thật. Sản phẩm có thể đưa lên GitHub để cộng đồng sử dụng và đánh giá.

## 2. Kiến trúc

Web: người dùng → giao diện HTML/CSS/JS → Web Crypto → vùng nhớ nhận → so sánh hash → tải kết quả. Không có backend nhận tệp.

CLI: người dùng → argparse → SSHClient (known_hosts + SSH key) → kênh SSH → subsystem SFTP → filesystem theo quyền tài khoản. Paramiko triển khai SSH/SFTP; ứng dụng chịu trách nhiệm quản lý tệp tạm, kiểm tra hash và báo lỗi.

## 3. Cơ sở lý thuyết

SFTP là SSH File Transfer Protocol. Nó hỗ trợ đọc, ghi, liệt kê và quản lý tệp trên kênh SSH. SFTP không phải FTP thêm SSL; FTPS là họ giải pháp FTP dùng TLS. SSH transport cung cấp mã hóa, xác thực máy chủ và toàn vẹn. Các thuật toán được thương lượng; không phải mọi phiên SFTP đều sử dụng AES-GCM hoặc ECDH P-256.

Web demo dùng ECDH P-256 để tạo khóa chung và AES-GCM để minh họa mã hóa có xác thực. Không sao chép wire format hay quy trình KDF của SSH. Bước host key trên web chỉ là trạng thái kịch bản. So sánh SHA-256 đầu cuối là kiểm tra bổ sung của ứng dụng, không thay thế authentication tag/MAC của SSH.

## 4. Yêu cầu và tiêu chí nghiệm thu

| Yêu cầu | Cách kiểm tra | Kết quả kỳ vọng |
|---|---|---|
| Truyền tệp demo | Chọn thành công rồi bắt đầu | 100%, hash trùng, tải tệp nhận được |
| Host key sai | Chọn khóa không khớp | Dừng bước 1 |
| Xác thực sai | Chọn xác thực thất bại | Dừng bước 3 |
| Tệp bị sửa | Chọn dữ liệu bị sửa | AES-GCM từ chối giải mã; không có nút tải kết quả |
| Mất mạng | Chọn mất kết nối | Dừng khi đang truyền; có thể thử lại |
| Hủy | Bấm hủy trong phiên | Không công bố tệp đích |
| Tệp lớn | Chọn tệp >10 MiB | Báo giới hạn, giữ tệp hợp lệ trước đó |
| Tệp rỗng/nhị phân/Unicode | Chọn rồi truyền | Khôi phục chính xác byte |
| CLI host key lạ/thay đổi | Dùng known_hosts trống/sai | Từ chối trước xác thực |
| CLI xác thực | Dùng private key không được cấp quyền | Từ chối |
| CLI upload/download | Server lab, tệp có hash đối chiếu | Byte trùng, verified=true |
| CLI không ghi đè | Truyền đến tên đã tồn tại | Báo lỗi, giữ dữ liệu cũ |
| Kiểm tra hash sai | Test giả lập digest sai | Từ chối và dọn file tạm |

## 5. Mô hình đe dọa

- Nghe lén: SSH bảo vệ dữ liệu đang truyền; web chỉ minh họa mã hóa trong bộ nhớ.
- Giả mạo server: CLI dùng RejectPolicy và known_hosts đã xác minh. Web mô phỏng tình huống.
- Thay đổi dữ liệu: SSH đảm bảo toàn vẹn; demo kiểm chứng tag AES-GCM. SHA-256 phát hiện sai khác khi đọc lại.
- Lộ khóa: không đặt secret trong repo; passphrase nhập qua getpass. Thuật toán hash không bảo vệ private key.
- Mất mạng: không công bố tệp chưa xác minh; có thể còn file partial nếu không thể dọn từ xa.
- Quyền file: upload tạm chmod 0600; tài khoản server nên giới hạn vào thư mục chuyên dụng bằng cấu hình OpenSSH phù hợp.
- Ngoài phạm vi: server độc hại, endpoint bị xâm nhập, thay file sau xác minh, tính sẵn sàng trước DDoS.

## 6. Kịch bản thuyết trình 5–7 phút

1. (45 giây) Nêu bài toán và phân biệt SFTP/FTP/FTPS.
2. (60 giây) Giới thiệu hai thành phần web và CLI; giải thích giới hạn mô phỏng.
3. (90 giây) Chạy tệp mẫu; chỉ ra khóa phiên, bản mã, hash và tệp tải về.
4. (60 giây) Chạy tình huống sửa bản mã và host key sai.
5. (60 giây) Demo CLI với máy chủ thử nghiệm do nhóm chuẩn bị; nếu chưa có server, chạy unittest để trình diễn loopback và nói rõ đây là môi trường test.
6. (45 giây) Trình bày kết quả kiểm thử, repository, cách nhận issue và kế hoạch cải tiến.

## 7. Phân công gợi ý cho nhóm 3 người

- Thành viên 1: giao thức, sơ đồ kiến trúc, giải thích SSH và host key.
- Thành viên 2: giao diện, trạng thái phiên, trải nghiệm và demo lỗi.
- Thành viên 3: client Python, kiểm thử, tài liệu triển khai và GitHub.

## 8. Phát triển tiếp

Thêm server OpenSSH lab dạng container, truyền nhiều tệp, resume có đối chiếu chunk, giới hạn tốc độ, audit trail, test trên Windows/macOS và thẩm định độc lập. Nếu mở rộng web thành ứng dụng mạng thật, cần backend SSH bridge và cơ chế quản lý secret riêng; không gửi private key vào một website demo công khai.
