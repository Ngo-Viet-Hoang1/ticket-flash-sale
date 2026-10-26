# ADR-0007: Mô hình 3 bảng `Payments`, Adapter `IPaymentGateway` và QR Vé ký HMAC-SHA256

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-13

## Context

Khi triển khai hoàn chỉnh luồng thanh toán và phát hành vé (`Stage 1.2`) nối tiếp `CreateOrder` (`Booking`), hệ thống cần giải quyết đồng thời 3 bài toán thiết kế:

1. **Truy vết thanh toán vs. Độ phức tạp V1 (Simplicity First):** Cần lưu đủ từng lần thử thanh toán (`Failed` rồi retry), chống trùng webhook at-least-once và chứng từ hoàn tiền, nhưng không nên đẻ thêm bảng Audit Log chuyển trạng thái riêng (`payment_status_history`) hay sổ cái kép (`ledger_entries`) khi bài toán lõi của đồ án là flash-sale concurrency và hệ thống chưa có ví người dùng / chia payout.
2. **Độc lập cổng thanh toán cho Benchmark & Demo:** Benchmark k6 V0/V1 và các Integration Test race condition (như *Late Webhook sau 5p1s*, *Duplicate Webhook song song*) không thể chạy chống vào PayPal/VNPay Sandbox ngoài Internet, nhưng hệ thống vẫn cần khả năng cắm cổng Sandbox ngoài về sau mà không đụng vào lõi nghiệp vụ.
3. **Chống giả mạo vé điện tử:** `Ticket.QrPayload` cần được kiểm chứng tính toàn vẹn tức thì tại cổng sân vận động mà không cần lưu khóa nặng hay phụ thuộc dịch vụ ngoài.

## Options Considered

1. **Mô hình 4+ bảng kèm `payment_status_history` hoặc Double-Entry Ledger:** Chuẩn cho hệ thống fintech đa bên / CSKH chuyên sâu, nhưng dư thừa so với phạm vi V1 và làm UI/DB cồng kềnh không cần thiết.
2. **Gắn PayPal/VNPay Sandbox trực tiếp vào Orchestrator + chuỗi QR UUID thuần:** Khó test race condition, bị giới hạn rate-limit khi benchmark k6, và QR dễ bị giả mạo.
3. **Mô hình 3 bảng `payments.*` + Adapter `IPaymentGateway` + QR ký HMAC-SHA256:** Tối giản, dễ giải thích khi bảo vệ luận văn, cô lập cổng thanh toán ngoài qua Adapter Pattern, và bảo vệ QR vé bằng chữ ký mật mã đối xứng `TicketSigningKey`.

## Decision

1. **Tổ chức schema `payments.*` gồm đúng 3 bảng (Operational Attempts + Idempotency + Compensation):**
   - `payment_transactions`: mỗi lần khách bấm thanh toán tạo 1 dòng (`Pending` → `Succeeded` / `Failed` → `Refunded`), với cặp partial unique index tường minh tên logic: `ux_payment_transactions_order_pending` (chỉ tạo khi thực sự bấm thanh toán, tránh zombie `Pending`) và `ux_payment_transactions_order_succeeded`.
   - `webhook_events`: khóa idempotency 2 pha (`Processing → Processed`) theo `UNIQUE(provider, provider_event_id)` giúp khôi phục an toàn nếu crash giữa ranh giới `Payments ↔ Booking`.
   - `refunds`: chứng từ hoàn tiền (`UNIQUE(order_id)`).
2. **Cô lập cổng thanh toán qua `internal interface IPaymentGateway`:**
   - Giai đoạn V1 cài đặt `MockPayGateway` (deterministic `< 10ms`, phục vụ k6 & Integration Test). Khi cần demo cổng ngoài (như `PayPalSandboxGateway`), chỉ cần thêm 1 adapter mới và đổi `Payments:Provider` mà không sửa `PaymentOrchestrator`, `Booking` hay schema DB.
3. **Ký `QrPayload` bằng HMAC-SHA256 (`Booking:TicketSigningKey`):**
   - Định dạng `v1.{ticketId:N}.{ticketCode}.{Base64Url(HMACSHA256(key, $"v1.{ticketId:N}.{ticketCode}.{eventId:N}.{eventSeatId:N}"))}`.

## Consequences

- **Pitfall EF Core 10 cần ghi nhớ:** Khi khai báo nhiều `HasIndex` trên cùng cột `OrderId` với các filter khác nhau, bắt buộc truyền tên logic tường minh ở tham số thứ 2 (`builder.HasIndex(p => p.OrderId, "ux_...")`) để EF Core không âm thầm ghi đè mất index đầu tiên.
- **Thứ tự khóa chống Deadlock (`40P01`):** Mọi thao tác xác nhận đơn (`ConfirmOrder`), hủy đơn (`CancelOrder`) và dọn dẹp (`OrderExpirationScanner`) luôn khóa dòng `booking.orders` trước rồi mới cập nhật `booking.event_seats`, tách biệt hoàn toàn với `CreateOrder` (chỉ khóa `event_seats`).
- **Bảo vệ đường biên webhook:** `POST /api/v1/payments/webhook` xác thực HMAC bằng `CryptographicOperations.FixedTimeEquals` trên raw body bytes kèm giới hạn kích thước request (`64 KB`).
