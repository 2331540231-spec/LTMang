# Kết quả kiểm thử — 02/11/2026

## Tự động: 15/15 đạt

JavaScript / Node: 10/10 đạt.

- ECDH và AES-GCM round trip: dữ liệu rỗng, Unicode, nhị phân.
- Từ chối bản mã, IV và tag bị sửa.
- Từ chối khóa của phiên khác.
- SHA-256 đối chiếu test vector chuẩn `abc`.
- Controller với DOM double: thành công, host key sai, xác thực sai, sửa dữ liệu, mất mạng, hủy.

Python: 5/5 đạt qua TCP loopback SSH/SFTP thật với Paramiko.

- Truyền lên, tải xuống và liệt kê: nhị phân 350.000 byte, rỗng, Unicode; từ chối ghi đè.
- Host key thay đổi: từ chối.
- Host key chưa được tin cậy: từ chối.
- SSH user key không được cấp quyền: từ chối.
- Hash không khớp khi upload: từ chối và dọn staging.

## Kiểm tra giao diện và giới hạn

- Đã mở giao diện desktop, kiểm tra bố cục, trường chọn kịch bản và tệp mẫu.
- Đã kiểm tra thông báo khi Web Crypto không khả dụng tại preview HTTP.
- Demo HTTPS đã triển khai thành công nhưng trình duyệt kiểm thử bị chặn bởi đăng nhập của site riêng tư. Chưa chạy kiểm thử end-to-end đầy đủ trong trình duyệt HTTPS, chưa thử tải tệp từ UI hoặc kiểm tra trên thiết bị di động thật.
- Controller test dùng DOM double, không thay thế browser E2E.
- CLI chưa được kiểm thử với máy chủ OpenSSH bên ngoài hoặc máy chủ của người dùng.
- Socket reset trong log khi đóng kết nối test không khiến test thất bại.

## Cần kiểm tra thêm trước khi nộp bài

1. Mở demo bằng tài khoản được cấp quyền hoặc chạy localhost theo README.
2. Truyền tệp mẫu, tải xuống rồi so sánh nội dung.
3. Thử 4 kịch bản lỗi, hủy và tệp vượt 10 MiB.
4. Chạy CLI với máy chủ OpenSSH lab do nhóm quản lý.
5. Đẩy mã nguồn lên GitHub và nhận đánh giá thực tế; hiện chưa có phản hồi cộng đồng được thu thập.
