# ADR-0001: Tổ chức Modular Monolith theo 4 Bounded Contexts

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-09 (Cập nhật mô hình 5 bảng Booking: 2026-12-11)

## Context

Thiết kế ban đầu tách backend thành 6 module dựa theo từng bảng dữ liệu (`Identity`, `Events`, `Reservations`, `Orders`, `Payments`, `Tickets`), trong đó `events.event_seats` lại nằm ở `Events`. Điều này làm ranh giới giao dịch (transactional boundary) bị xé lẻ: giữ ghế (`EventSeat`), chốt đơn (`Order`) và phát hành vé (`Ticket`) vốn phải đảm bảo nhất quán tức thì (`oversell_count = 0`) lại nằm ở các schema khác nhau và bị NetArchTest cấm truy cập chéo.

Hơn nữa, khi UX đi thẳng từ chọn ghế sang checkout 5 phút, việc tách thêm `reservations` + `reservation_seats` song song với `orders` + `order_items` tạo ra Dual Source of Truth về trạng thái ghế và buộc đồng bộ 2 máy trạng thái chờ dư thừa (trong khi lịch sử giao dịch tài chính bất biến đã được module `Payments` cô lập riêng).

## Options Considered

1. **Giữ 6 modules rời rạc:** Phải điều phối 2PC/Saga nội bộ cho thao tác giữ ghế, tăng độ trễ và tạo cửa sổ crash giữa `EventSeat` và `Order`.
2. **Microservices ngay từ đầu:** Vượt quá phạm vi bài toán, thêm chi phí mạng, distributed transactions và vận hành hạ tầng không cần thiết cho mục tiêu đo đạc kiểm soát đồng thời.
3. **Lightweight Modular Monolith với 4 Bounded Contexts (`Identity`, `Events`, `Booking`, `Payments`) và mô hình 5 bảng gọn trong `Booking`:** Gom toàn bộ vòng đời kho ghế, đơn hàng kiêm giữ chỗ 5 phút và vé điện tử (`event_sale_windows`, `event_seats`, `orders`, `order_items`, `tickets`) vào chung Bounded Context `Booking`, trong đó `event_seats` là nguồn sự thật duy nhất về trạng thái ghế còn `order_items` là hóa đơn lịch sử bất biến không chứa `status`.

## Decision

Chốt kiến trúc **4 Bounded Contexts** (`Identity`, `Events`, `Booking`, `Payments`), mỗi module 1 project `.csproj` và 1 schema PostgreSQL cô lập (`identity`, `events`, `booking`, `payments`). Schema `booking` gồm đúng 5 bảng: `event_sale_windows`, `event_seats`, `orders`, `order_items`, `tickets`.

## Consequences

- Đường nóng giữ ghế và chốt vé chạy trên **1 Local ACID transaction** tại PostgreSQL, triệt tiêu hoàn toàn nguy cơ Dual Source of Truth giữa `EventSeat` và `Order`.
- Khớp 1-1 với kiến trúc 4 Microservices khi cần tách dịch vụ trong tương lai.
- Bài toán **Saga & Compensation** vẫn tồn tại đúng bản chất thực tế tại ranh giới **`Booking` ↔ `Payments`** (webhook bất đồng bộ từ cổng thanh toán ngoài, ví dụ đơn đã `Expired` nhưng nhận webhook muộn sẽ chuyển `RefundRequired`).
