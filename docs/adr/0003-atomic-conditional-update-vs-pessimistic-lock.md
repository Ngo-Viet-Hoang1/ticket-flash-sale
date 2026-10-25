# ADR-0003: Atomic Conditional Update (CAS) so sánh với `SELECT FOR UPDATE` & Chống Deadlock

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-09 (Cập nhật cho mô hình 5 bảng: 2026-12-11; bổ sung Write Skew & Deferred FK: 2026-12-12)

## Context

Trong đợt mở bán flash-sale (1.000–5.000 VU cùng tranh chấp 1 hoặc một nhóm ghế), cần đảm bảo bất biến tuyệt đối `oversell_count = 0` và thực hiện thực nghiệm đối chiếu giữa cơ chế baseline (`SELECT ... FOR UPDATE`) và cơ chế tối ưu. Ngoài ra, giao dịch giữ nhiều ghế (tối đa 4 ghế) có nguy cơ deadlock (`40P01`) nếu các request gửi danh sách ghế theo thứ tự ngược nhau.

## Options Considered

1. **Pessimistic Lock (`SELECT ... FOR UPDATE`):** Giữ row lock trong suốt giao dịch ứng dụng → hàng đợi khóa kéo dài, cạn kiệt connection pool. Dùng làm **V0 Baseline**.
2. **EF Core Optimistic Concurrency (`SaveChanges` + bắt `DbUpdateConcurrencyException`) yêu cầu client gửi `expectedVersion`:** Tốn 2 round-trip DB, chi phí ChangeTracker cao, và dễ gây 409 giả khi ghế hết hạn vừa tự mở lại.
3. **Atomic Conditional Update (`ExecuteUpdateAsync`) dựa trên state-predicate thuần túy:** Thực thi trong 1 câu `UPDATE ... WHERE status = 'Available' OR (status = 'Held' AND held_until <= @now)`, gán `owner_user_id = @userId`, `held_until = @expiresAt`, `current_order_id = @orderId` (không cần cột `Version` dư thừa).

## Decision

- Dùng **Atomic Conditional Update** làm **V1 chính**, bọc trong `ISeatHoldStrategy` (~50 dòng) cấu hình qua `Booking:HoldStrategy` (`PessimisticLock` | `AtomicCas`) để so sánh V0 vs V1 trên cùng 1 bản build.
- Bắt buộc sắp xếp xác định `OrderBy(EventSeatId)` trước khi khóa/cập nhật nhiều ghế (Deterministic Lock Ordering) để triệt tiêu deadlock `40P01` (có công tắc `Booking:EnableDeterministicLockOrdering` mặc định `true`, chỉ tắt trong test tái hiện `40P01`).
- **Chống Write Skew vượt quota 4 ghế/user/event:** Ở đầu transaction `CreateOrder` (Level 1), gọi `SELECT pg_advisory_xact_lock(@lockKey)` với khóa 64-bit xác định băm SHA-256 từ `(eventId, userId)` rồi mới đếm ghế hiệu lực (`Sold` + `Held` còn hạn) qua `ix_event_seats_event_owner_active`, sau đó mới vào Level 2 (`event_seats` theo `Id ASC`) — không cần bảng phụ, 0 tranh chấp giữa các user khác nhau và bảo toàn phân cấp khóa không deadlock.
- **Zero-Dead-Tuple CAS bằng `DEFERRABLE INITIALLY IMMEDIATE` (opt-in):** Đổi FK `fk_event_seats_orders_current_order_id` sang `DEFERRABLE INITIALLY IMMEDIATE` (giữ hành vi `IMMEDIATE` an toàn cho Seeder/Scanner, tránh RAM bloat và lock amplification của `INITIALLY DEFERRED` toàn cục). Riêng transaction `CreateOrder` bật `SET CONSTRAINTS booking.fk_event_seats_orders_current_order_id DEFERRED;` (chạm tối đa 1–4 ghế) để chạy CAS `UPDATE event_seats` với `orderId` sinh sẵn (`Guid.CreateVersion7()`) **trước** khi `INSERT orders`/`order_items`.
- **`event_seats` là Single Source of Truth duy nhất:** bảng `order_items` chỉ lưu hóa đơn lịch sử bất biến (không có `status` cạnh tranh), nên khi `CreateOrder` dùng inline CAS thu hồi trực tiếp ghế `Held` đã hết hạn (`held_until <= @now`), transaction chỉ cập nhật đúng dòng `event_seats` được chọn và chèn `Order` mới, không khóa chéo hay sửa `Order` cũ của người trước (tránh deadlock và giữ hot-path tối đa).
- Bảo vệ đa tầng tại PostgreSQL bằng `ck_event_seats_state_invariant` kiểm soát cả 3 trạng thái (`Available`, `Held`, `Sold` với `owner_user_id`, `held_until`, `current_order_id`), partial index `ix_event_seats_event_owner_active` (`WHERE status <> 'Available'`) để đếm hạn mức 4 ghế/user/event trong 1 query, và partial unique index `ux_tickets_active_event_seat` (`WHERE status <> 'Voided'`) chặn bán trùng vé ở tầng DB.
- Khi xác nhận thanh toán, thực hiện All-or-Nothing CAS `WHERE current_order_id = @orderId AND status = 'Held'` và bắt buộc kiểm tra `affected == orderItemCount`; nếu thiếu bất kỳ ghế nào (đơn đã hết hạn và có ghế bị người khác lấy), rollback toàn bộ, nhả các ghế còn lại của đơn và chuyển `Order` sang `RefundRequired`.

## Consequences

- Triệt tiêu `lock_wait` kéo dài, 99% request thua nhận `409 Conflict` ngay sau 1 round-trip.
- Các request thua tại $T=0$ có `affected = 0` không cấp phát 32-bit XID, không ghi WAL và không tạo dead tuple rác trên `orders` / `order_items`.
- Ngăn chặn tuyệt đối lỗ hổng Write Skew khi cùng một user bắn song song nhiều request chọn các ghế khác nhau, mà không tăng contention giữa những user khác nhau.
- Không còn Dual Source of Truth hay khóa chéo giữa đơn mới và đơn hết hạn trên đường nóng.
- Có sẵn công tắc sạch để chạy benchmark đối chứng V0 vs V1 và test tái hiện deadlock `40P01`.
