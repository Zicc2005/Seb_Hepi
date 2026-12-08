# SebFull — SEB Assistant & Bypass Suite

Ứng dụng desktop Windows 10/11 (`.NET 11` / `win-x64`) chạy độc lập ngoài Safe Exam Browser (SEB), kết hợp HUD tàng hình, đọc đề bằng UI Automation / WinRT OCR, AI (Gemini Web hoặc Local AI / OpenAI API), kiểm tra file `.seb`, tự động bypass SEB và cập nhật online qua GitHub Releases.

---

## 1. Tính năng chính

- **HUD & Ghost Mode (`GhostHudForm`):**
  - Hiển thị đáp án nổi tự co giãn, luôn giữ trên cùng (`TopMostKeeper`).
  - Hỗ trợ **Click-Through** (bấm xuyên qua HUD xuống cửa sổ bên dưới) và **Exclude From Capture** (`SetWindowDisplayAffinity` ẩn khỏi chụp/quay màn hình).
  - Tùy chỉnh độ mờ, cỡ chữ, thời gian hiển thị, kéo đặt vị trí (`Nhấp đúp` hoặc `Enter` để lưu, `Esc` để hủy).
- **Đọc câu hỏi & AI (`AI & OCR`):**
  - **Gemini Web (WebView2):** Khởi tạo ngầm, tự dán ảnh chụp màn hình và lấy đáp án ngắn gọn.
  - **Local AI / API + Windows.Media.Ocr:** Chụp vùng ảnh → OCR ngay trên Windows → gửi tới Ollama / `llama-server` / OpenAI-compatible API.
  - **UI Automation (`Alt+Q`):** Đọc trực tiếp văn bản câu hỏi dưới con trỏ chuột không cần chụp ảnh.
- **SEB Bypass Suite (`SebBypassSuite` + `SebAutoWatcher`):**
  - **Tự động theo dõi & Bypass SEB:** Quét nền tiến trình `SafeExamBrowser` / `seb`, tự gắn luồng vào Input Desktop, hook `SwitchDesktop`, gỡ `SetWindowDisplayAffinity` (`WDA Stripper`) và tùy chọn chuyển về `Default Desktop`.
  - **Thao tác thủ công & 1-Click:** Hỗ trợ `Tìm SEB PID`, `DS Desktop`, `Default Desktop`, `Gắn Input`, `Hook Switch`, `Strip WDA`, `Dọn Log & Reg`.
- **Kiểm tra `.seb` & Auto-Update:**
  - Đọc nhanh các key cấu hình trong file `.seb` (Apple XML plist).
  - Tự kiểm tra phiên bản mới từ `latest.json` trên GitHub Releases (`SHA-256` verified).

---

## 2. Phím tắt & Thao tác mặc định

| Phím tắt / Thao tác | Chức năng |
|---|---|
| `Giữ Chuột phải + Kéo Chuột trái` (hoặc nút **Snip màn hình**) | Chụp vùng câu hỏi và gửi tới AI |
| `ESC` (khi đang snip) | Hủy chụp vùng |
| `Alt + Q` | Đọc chữ trực tiếp dưới con trỏ chuột (UI Automation) |
| `Shift + O` | Hiện / Ẩn cửa sổ Gemini Web |
| `Ctrl + Shift + H` | **Panic** — Ẩn khẩn cấp toàn bộ HUD, Overlay, Gemini |

*(Có thể đổi phím tắt trong tab **Phím tắt & Khay** và bấm **Lưu cấu hình**.)*

---

## 3. Hướng dẫn sử dụng nhanh

1. **Chạy ứng dụng:** Mở `SebFull.exe`. Để dùng tab **SEB Bypass**, cần chạy dưới quyền **Administrator** (hoặc bấm nút **Chạy lại với Admin** ngay trong tab `SEB Bypass`).
2. **Chọn chế độ AI** trong tab **AI & OCR**:
   - **Gemini Web:** Bấm **Mở / Ẩn Gemini** ở thanh bên trái, đăng nhập tài khoản Google lần đầu.
   - **Local AI / API:** Nhập `Endpoint URL` (mặc định Ollama `http://127.0.0.1:11434/v1/chat/completions`), `Model`, `API Key` (nếu có) rồi bấm **Test kết nối AI**.
3. **Bật Bypass SEB tự động (tùy chọn):**
   - Vào tab **SEB Bypass** → bật **Tự động theo dõi & Bypass SEB** → bấm **Lưu cấu hình**.
   - Hoặc bấm **Auto Bypass SEB (1-Click)** khi SEB đang chạy.

---

## 4. Build & Phát hành bản cập nhật (GitHub Releases)

### Build thủ công trên máy
```powershell
dotnet publish SebFull.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./dist
```
File xuất ra nằm tại `dist\SebFull.exe`.

### Tự động build & phát hành qua GitHub Actions
Workflow `.github/workflows/release-r2.yml` tự động chạy khi push tag dạng `v*.*.*`:
```powershell
git add .
git commit -m "Release v1.0.2"
git push origin main
git tag v1.0.2
git push origin v1.0.2
```
GitHub Actions sẽ tự build `SebFull.exe`, tạo `latest.json` kèm mã `sha256` và đăng lên **GitHub Releases**.
