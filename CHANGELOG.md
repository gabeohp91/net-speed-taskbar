# Nhật ký thay đổi — Tốc độ mạng

## 1.2.0 — 2026-12-12

### Thêm
- Nhấp đúp vào chữ trên taskbar mở cửa sổ Tuỳ chỉnh, áp dụng ngay khi đổi, có ô xem trước: số dòng (cả hai / chỉ tải xuống / chỉ tải lên), thứ tự dòng, nhãn từng dòng, phông chữ (tên, cỡ, đậm), màu chữ (tự theo taskbar hoặc màu riêng cho từng dòng), căn trái/phải, khoảng cách tới nút ^, đơn vị, card mạng, chu kỳ cập nhật (0,5 đến 5 giây), khởi động cùng Windows, khôi phục mặc định.
- Mục "Tuỳ chỉnh…" trong menu chuột phải.
- Icon riêng của app (mũi tên lên cam, xuống xanh trên nền xanh đêm), nhúng trong exe; nguồn vẽ ở `tools/ve_icon.py`.

### Thay đổi
- Nhấp đơn chờ hết thời gian nhấp đúp của Windows rồi mới mở bảng theo dõi.
- Nhãn trục thời gian của đồ thị theo chu kỳ cập nhật.

## 1.1.0 — 2026-12-12

### Thay đổi
- Hiển thị chính chuyển sang chữ trên taskbar giống TrafficMonitor: 2 dòng "↑: 0.00 KB/s" / "↓: 0.00 KB/s", cửa sổ con trong suốt gắn vào taskbar, sát bên trái nút ^, tự dời theo khay hệ thống, theo màu taskbar sáng/tối.
- Bấm trái vào chữ mở bảng theo dõi, bấm phải mở menu (như icon cũ).
- Icon khay chỉ còn là dự phòng khi không gắn được vào taskbar; bỏ phần tự ghim icon.
- Đo mạng chạy ở luồng nền để không làm khựng taskbar; tự gắn lại khi Explorer khởi động lại.
- Thêm `app.manifest` (khai Windows 8+ và DPI-aware).

## 1.0.0 — 2026-12-12

### Thêm
- Icon khay vẽ tốc độ tải xuống (dòng trên, xanh) và tải lên (dòng dưới, cam), cập nhật mỗi giây, theo màu taskbar sáng/tối, nét theo DPI.
- Tự ghim icon ra ngoài cạnh nút ^ trên Windows 11 (chỉ khi người dùng chưa tự chọn).
- Bảng theo dõi khi bấm icon: tốc độ hiện tại, đồ thị 60 giây, tổng lưu lượng, đỉnh.
- Menu chuột phải: đơn vị Byte/Bit, chọn card mạng (tự động theo card có cổng ra Internet), khởi động cùng Windows, thoát.
- Chế độ tự kiểm `--tu-kiem <thư mục>` vẽ icon và bảng ra PNG.

