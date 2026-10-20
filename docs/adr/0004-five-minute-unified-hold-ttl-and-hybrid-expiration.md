# ADR-0004: Thống nhất Hold TTL 5 phút, cơ chế hết hạn lai & `OrderExpirationScanner`

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-09 (Cập nhật đặc tả Scanner & mô hình 5 bảng: 2026-12-11)

## Context

Tài liệu cũ tồn tại độ lệch thời gian giữa Hold Reservation (10 phút), Order (15 phút), Payment (30 phút) và UI preview (5 phút). Trong 30–60 phút đầu flash-sale, TTL quá dài làm kho vé bị "đóng băng" bởi người bỏ giỏ, còn việc lệch TTL giữa giữ chỗ và `Order`/`Payment` làm tăng tỷ lệ xung đột webhook thanh toán đến sau khi ghế đã nhả. Đồng thời, nếu Background Worker quét quá dày hoặc thiếu index/batching, nó có thể gây tải thừa hoặc tranh khóa với luồng đặt vé chính.

## Options Considered

1. **Giữ nhiều mốc TTL khác nhau (10p / 15p / 30p):** Dễ gây tình trạng đơn hàng/thanh toán còn hiệu lực sau khi ghế đã bị giải phóng cho người khác.
2. **Chỉ dùng Background Sweeper (30s):** Người dùng bị chặn giữ lại ghế vừa hết hạn tới tối đa 30 giây.
3. **Thống nhất 1 mốc `ExpiresAt = CreatedAt + 5 phút` trên `Order` + Hybrid Expiration:** Dùng chung 1 `ExpiresAt` cho `Order` (`Pending`) và `Payment` (giữ ghế và thanh toán gộp chung cửa sổ 5 phút); kết hợp Lazy Evaluation khi đọc, Inline Atomic CAS thu hồi trực tiếp ghế hết hạn khi ghi, và `OrderExpirationScanner` chạy định kỳ có kiểm soát tải.

## Decision

Chốt **Hold TTL thống nhất = 5 phút** với cơ chế hết hạn lai không có grace-period ẩn (`expires_at <= now` thống nhất giữa Read, CAS Reclaim, Payment Confirm và Scanner):

1. **Lazy Read Expiry & Inline CAS Reclaim:** Sơ đồ ghế coi ghế `Held` có `held_until <= now` là `Available` ở mức 0 ms lag; `CreateOrder` có thể thu hồi ngay ghế đó qua Atomic CAS mà không phải chờ worker.
2. **Đặc tả `OrderExpirationScanner` (triển khai ở Phase P1):**
   - **Tần suất nền:** **`10 giây / lần`** (`Booking:ExpirationScanner:IntervalSeconds`), dùng `PeriodicTimer` trong `BackgroundService` (không chồng chéo tick).
   - **Partial Index:** Truy vấn qua `ix_orders_pending_expires_at` (`WHERE status = 'Pending'`); khi rảnh mất `< 0.3 ms`, gần như `0%` tải DB.
   - **Batched & Lock-safe Cleanup:** Mỗi transaction chỉ lấy tối đa `BatchSize = 100` đơn bằng `SELECT id FROM booking.orders WHERE status = 'Pending' AND expires_at <= @now ORDER BY expires_at LIMIT 100 FOR UPDATE SKIP LOCKED`, chuyển `Order` → `Expired`, và chỉ nhả ghế thuộc đúng đơn đó (`WHERE current_order_id = ANY(@orderIds) AND status = 'Held'`) để không bao giờ nhả nhầm ghế vừa bị người mới thu hồi qua Inline CAS.
   - **Adaptive Drain:** Nếu một batch trả đủ `100` đơn (còn backlog cao điểm), worker nghỉ `250 ms` rồi xả tiếp batch kế tiếp (giới hạn tối đa **10 batch liên tiếp / chu kỳ** để nhường connection pool cho hot-path); nếu `< 100` đơn thì ngủ lại trọn `10 giây`.

## Consequences

- Kho vé quay vòng nhanh trong 30–60 phút đỉnh tải; đồng bộ 1-1 với bộ đếm ngược trên Frontend và dễ kiểm thử deterministic bằng `TimeProvider`.
- Toàn bộ đơn quá hạn (kể cả các ghế anh em chưa bị người mới lấy trong đơn nhiều ghế) được dọn dẹp theo kiểu All-or-Nothing mà không khóa chéo đường nóng hay làm quá tải PostgreSQL.
