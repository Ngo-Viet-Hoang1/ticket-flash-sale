# Architecture Decision Records (ADRs)

Thư mục này lưu giữ các quyết định kiến trúc quan trọng (theo chuẩn MADR) của hệ thống **TicketFlashSale**. Mỗi ADR ghi rõ bối cảnh, các phương án đã cân nhắc, quyết định cuối cùng và hệ quả kỹ thuật.

| ID | Quyết định | Trạng thái | Ngày |
|---|---|---|---|
| [ADR-0001](0001-modular-monolith-four-bounded-contexts.md) | Tổ chức Modular Monolith theo 4 Bounded Contexts (`Identity`, `Events`, `Booking`, `Payments`) | Accepted | 2026-12-09 |
| [ADR-0002](0002-api-composition-and-event-sale-window-snapshot.md) | API Composition tại tầng API và snapshot `event_sale_windows` cho đường nóng | Accepted | 2026-12-09 |
| [ADR-0003](0003-atomic-conditional-update-vs-pessimistic-lock.md) | Atomic Conditional Update (`ExecuteUpdateAsync`) so sánh với V0 `SELECT FOR UPDATE` & chống Deadlock | Accepted | 2026-12-09 |
| [ADR-0004](0004-five-minute-unified-hold-ttl-and-hybrid-expiration.md) | Thống nhất Hold TTL 5 phút và cơ chế hết hạn lai (Lazy + Batched Sweeper) | Accepted | 2026-12-09 |
| [ADR-0005](0005-in-memory-cache-v1-before-redis-v2.md) | Dùng In-Memory Cache ở V1 đơn node, chỉ thêm Redis ở V2 khi scale multi-instance | Accepted | 2026-12-09 |
| [ADR-0006](0006-fixed-resource-budget-benchmarking-and-sync-saga-v1.md) | Thực nghiệm V0 vs V1 trên tài nguyên cố định và xử lý Post-Payment đồng bộ idempotent + Saga Compensation | Accepted | 2026-12-09 |
| [ADR-0007](0007-payments-audit-trail-gateway-adapter-and-signed-qr.md) | Mô hình 3 bảng `Payments`, Adapter `IPaymentGateway` và QR Vé ký HMAC-SHA256 | Accepted | 2026-12-13 |
