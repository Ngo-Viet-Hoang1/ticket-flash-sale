# ADR-0002: API Composition tại tầng API và snapshot `event_sale_windows`

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-09 (Cập nhật: 2026-12-12)

## Context

Sau khi di dời `event_seats` sang `Booking`, các endpoint công khai (`GET /api/v1/events/{id}`, `GET /api/v1/events/{id}/sections/{sectionId}/seats`) cần ghép thông tin tĩnh từ `Events` với trạng thái ghế live từ `Booking`. Đồng thời, đường nóng ghi `POST /api/v1/orders` cần kiểm tra sự kiện đang `OnSale` mà không được join chéo schema `events.*`.

## Options Considered

1. **Đặt Query Contracts chéo module trong `TicketFlashSale.Shared`:** Dễ khiến `Shared` phình to với DTO nghiệp vụ và tạo phụ thuộc runtime `Events ↔ Booking`.
2. **Tách thêm 4 project `*.Contracts` riêng (tổng 8 projects):** Chặt ở compile-time nhưng tăng gấp đôi số project, đi ngược triết lý Lightweight Modular Monolith (1 project/module).
3. **API Composition tại `TicketFlashSale.API` + Snapshot `booking.event_sale_windows`:** Tầng `API` đóng vai trò BFF/Gateway ghép `Events` và `Booking` cho luồng đọc; `Booking` giữ bảng `event_sale_windows` gọn nhẹ cho Write Gate.

## Decision

Áp dụng **API Composition** tại `EventsController` (giữ nguyên 100% URL và JSON contract cho Next.js Frontend) và lưu snapshot `booking.event_sale_windows` trong schema `booking`.

## Consequences

- `Events` và `Booking` cô lập 100%, không tham chiếu lẫn nhau và giữ `Shared` sạch sẽ.
- Đường nóng ghi `POST /api/v1/orders` chỉ dùng duy nhất `BookingDbContext` (1 connection/transaction), không gọi chéo module dưới tải 5.000 VU.
- **Publish-Freeze + Consumer-side Guard cho đồng bộ giá/metadata:** Giá `TicketTier` và cấu trúc ghế chỉ được sửa ở trạng thái `Draft`; khi chuyển `Published` thì đồng bộ snapshot sang `booking.event_sale_windows` & `booking.event_seats` và khóa cứng (Publish-Freeze). Nếu có sự kiện đồng bộ đến trễ khi `EventSaleWindow` đã sang `OnSale` hoặc đã có ghế `Held`/`Sold`, consumer tại `Booking` từ chối cập nhật và ghi cảnh báo; mọi `OrderItem` đã đặt luôn giữ bất biến `UnitPrice` tại thời điểm đặt.
