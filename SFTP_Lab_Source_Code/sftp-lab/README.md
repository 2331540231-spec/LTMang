# SFTP Lab — Giao thức SFTP và mô phỏng truyền tệp an toàn

Đồ án 03 · Ứng dụng thực tế · Giao diện tiếng Việt · MIT License.

## Bắt đầu trong 1 phút

Cài Python 3.10 trở lên. Giải nén, mở terminal tại thư mục dự án:

```sh
python -m http.server 8080 --directory dist
```

Mở http://localhost:8080 bằng Chrome/Edge/Firefox hiện đại. Trên Windows có thể dùng `py` thay `python`. Chọn **Bắt đầu truyền an toàn** để chạy tệp mẫu, sau đó thử các kịch bản lỗi. Cần localhost hoặc HTTPS cho Web Crypto; mở file HTML bằng cách nhấp đúp không được hỗ trợ. Bản web không cần cài thư viện Python.

## Phạm vi sản phẩm

| Thành phần | Hoạt động |
|---|---|
| Web demo | Chọn/kéo thả một tệp tối đa 10 MiB, tệp mẫu, tiến trình, hủy, tải kết quả và xuất log JSON |
| Mật mã web | ECDH P-256, AES-256-GCM, IV ngẫu nhiên 12 byte, tag 16 byte, SHA-256 thực bằng Web Crypto |
| Mô phỏng | Kết nối TCP/SSH, host key, xác thực, SFTP subsystem và truyền dữ liệu giữa hai vùng nhớ |
| Python CLI | SSH/SFTP thật: xác minh known_hosts, xác thực SSH key, list/upload/download, so sánh SHA-256 |
| Kiểm thử | Node test runner cho mật mã; Python unittest với máy chủ SSH/SFTP loopback dùng khóa tạm |

**Không tự xây dựng một giao thức mật mã mới.** SFTP là giao thức đã có; đồ án xây dựng ứng dụng sử dụng và minh họa SFTP. Web demo không gửi dữ liệu đến máy chủ SFTP thật. Hai khóa ECDH nằm cùng trình duyệt, không có xác thực chữ ký host key; vì vậy không tương đương một phiên SSH. Bộ đếm phần trăm là tiến trình minh họa, không phải tốc độ mạng đo thực tế.

## Cấu trúc

- `dist/index.html`, `style.css`, `app.js`: giao diện và điều khiển phiên.
- `dist/crypto.js`: các hàm mật mã Web Crypto.
- `sftp_client.py`: chương trình SFTP thật.
- `tests/`: kiểm thử mật mã, truyền file, host key và xác thực.
- `docs/THUYET_MINH.md`: kiến trúc, bảo mật, kịch bản thuyết trình, tiêu chí nghiệm thu.
- `.github/`: CI và mẫu báo lỗi.

## Chạy SFTP thật

### 1. Cài môi trường

```sh
python -m venv .venv
```

Windows PowerShell: `.venv\Scripts\Activate.ps1`. Linux/macOS: `source .venv/bin/activate`.

```sh
python -m pip install -r requirements.txt
```

### 2. Chuẩn bị máy chủ

Sử dụng một máy chủ OpenSSH/SFTP bạn có quyền truy cập. Quản trị viên phải bật subsystem SFTP, tạo tài khoản có quyền đọc/ghi thư mục thử nghiệm và cài **public key** của bạn vào `authorized_keys`. Không gửi private key.

Có thể tạo khóa bằng OpenSSH (có trên Windows 10/11 khi bật OpenSSH Client):

```sh
ssh-keygen -t ed25519 -f sftp_lab_ed25519
```

Nên đặt passphrase. Giữ private key `sftp_lab_ed25519` ngoài repository. Gửi file `.pub` cho quản trị viên.

### 3. Xác minh host key

Nhận fingerprint SHA-256 của host key qua kênh độc lập từ quản trị viên. Quản trị viên xem bằng `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` nếu máy chủ dùng khóa Ed25519.

Chạy `sftp -i sftp_lab_ed25519 student@YOUR_HOST`, đối chiếu fingerprint hiển thị với giá trị đã nhận, chỉ chấp nhận nếu khớp; thoát bằng `bye`. OpenSSH lưu khóa vào `~/.ssh/known_hosts` (Windows: `$HOME/.ssh/known_hosts`). Có thể dùng trực tiếp file này cho CLI. Khi dùng cổng khác 22, thêm `-P PORT` cho `sftp`; known_hosts phải có dạng `[host]:port`.

Không tin cậy đầu ra `ssh-keyscan` nếu chưa đối chiếu fingerprint độc lập. Khi khóa thay đổi, dừng để xác minh nguyên nhân với quản trị viên.

### 4. Các lệnh

Thay YOUR_HOST, username, đường dẫn key và known_hosts bằng giá trị thật. Đường dẫn remote phải nằm trong vùng được cấp quyền.

```sh
python sftp_client.py --host YOUR_HOST --user student --known-hosts /path/to/known_hosts --key /path/to/sftp_lab_ed25519 --ask-passphrase list /upload
python sftp_client.py --host YOUR_HOST --user student --known-hosts /path/to/known_hosts --key /path/to/sftp_lab_ed25519 --ask-passphrase upload ./demo.txt /upload/demo.txt
python sftp_client.py --host YOUR_HOST --user student --known-hosts /path/to/known_hosts --key /path/to/sftp_lab_ed25519 --ask-passphrase download /upload/demo.txt ./received.txt
```

Dùng `--port 2222` nếu cần. Bỏ `--ask-passphrase` chỉ khi dùng khóa không mã hóa trong môi trường lab. Passphrase được nhập kín, không nằm trong lệnh hay nhật ký.

CLI không ghi đè tệp có sẵn. Upload ghi vào tên tạm ngẫu nhiên, đặt quyền `0600`, đọc lại để so sánh hash, rồi rename không ghi đè. Download ghi vào file tạm có quyền riêng, đọc lại nguồn và so sánh hash trước khi công bố. Download cần filesystem hỗ trợ hard link (ví dụ NTFS/ext4/APFS); FAT/exFAT có thể báo lỗi, hãy chọn thư mục trên filesystem phù hợp. Thư mục cha phải tồn tại. Máy chủ phải hỗ trợ chmod và rename chuẩn SFTP, và tài khoản cần quyền đọc lại tệp vừa upload.

Mã thoát: 0 thành công, 1 lỗi vận hành/bảo mật, 2 sai tham số, 130 người dùng hủy. Mất mạng có thể khiến dọn file tạm trên server thất bại; CLI báo đường dẫn cần kiểm tra. Không có resume, không tự retry để tránh nhầm trạng thái.

## Kiểm thử

Node.js 20+ để chạy kiểm thử web; Python 3.10+ và requirements cho kiểm thử SSH:

```sh
node --test tests/*.test.js
python -m unittest discover -s tests -p 'test_*.py' -v
```

Máy chủ test chỉ bind `127.0.0.1` ở cổng ngẫu nhiên. Host key và user key sinh tạm trong thư mục kiểm thử, được dọn khi kết thúc. **Không triển khai máy chủ test làm dịch vụ thực tế.**

## Đưa lên GitHub để cộng đồng sử dụng và đánh giá

Bộ mã nguồn chưa được đưa lên tài khoản GitHub của bạn. Tạo repository rỗng tên `sftp-lab`, rồi chạy tại thư mục đã giải nén:

```sh
git init
git add .
git commit -m "Build SFTP learning lab and verified transfer client"
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/sftp-lab.git
git push -u origin main
```

Trước khi `git add`, giữ mọi private key, known_hosts, dữ liệu thật và log thật ngoài repo. `.gitignore` chặn các tên thông dụng nhưng không thể nhận diện mọi tên khóa tùy ý. Không đính kèm tệp hợp đồng hoặc dữ liệu nội bộ vào issue công khai.

Bật Issues; nhờ người dùng thử 5 kịch bản và tạo issue theo mẫu. README và MIT License cho phép cộng đồng đọc, chạy, sửa và góp ý. CI tự chạy kiểm thử sau khi push/PR. Để đưa web lên hosting tĩnh, phục vụ thư mục `dist` qua HTTPS; CLI Python chạy riêng trên máy người dùng, không chạy trong web hosting tĩnh.

## Giới hạn và hướng phát triển

- Chưa kiểm thử với máy chủ OpenSSH của người dùng; kiểm thử tích hợp hiện dùng Paramiko qua TCP loopback.
- Không bảo đảm an toàn trước máy chủ độc hại, thiết bị đầu cuối đã bị xâm nhập hoặc người có quyền sửa file sau xác minh.
- Chưa hỗ trợ đa tệp, resume, tốc độ thực, quản lý người dùng, quota, audit tập trung, mã hóa dữ liệu lưu trữ.
- Web dùng font hệ thống dự phòng nếu Google Fonts không tải được.
- Bản CLI là công cụ học tập có kiểm tra host key, không phải hệ thống quản lý truyền tệp doanh nghiệp đã được kiểm toán.

## Tài liệu tham khảo

- https://www.rfc-editor.org/rfc/rfc4253 — SSH transport, thương lượng và bảo vệ kênh.
- https://man.openbsd.org/sftp — OpenSSH SFTP.
- https://docs.paramiko.org/en/stable/api/client.html — SSHClient và RejectPolicy.
- https://docs.paramiko.org/en/stable/api/sftp.html — SFTP client, thao tác file và rename.
