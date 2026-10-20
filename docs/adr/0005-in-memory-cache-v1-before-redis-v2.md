# ADR-0005: In-Memory Cache ở V1 trước khi dùng Redis ở V2

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-09

## Context

Endpoint `GET /api/v1/events/{id}` tính số ghế trống theo từng khu vực bằng truy vấn `GROUP BY` trên 10.000 dòng `event_seats`. Dưới lưu lượng đọc đột biến 2.000–5.000 VU, đọc trực tiếp PostgreSQL không cache sẽ nhanh chóng bão hòa CPU/Pool DB.

## Options Considered

1. **Đưa Redis vào ngay từ V1:** Thêm chi phí network hop, serialization, và che khuất hiệu năng thực của các tối ưu ở tầng PostgreSQL khi chạy trên 1 instance cố định.
2. **In-Memory Cache (`HybridCache` / `IMemoryCache`) TTL ngắn (1–3 giây) ở V1:** Chống cache stampede ngay trong tiến trình API với độ trễ dưới 1ms, không thêm hạ tầng ngoài. Chuyển lên Redis ở **V2** khi mở rộng sang multi-instance.

## Decision

Dùng **In-Memory Cache (TTL 1–3s cho availability hotspot, TTL dài hơn cho catalog tĩnh)** ở **V1**. Đường ghi (`POST /reservations`) luôn đọc/ghi trực tiếp tại PostgreSQL làm Source of Truth. Chỉ bổ sung **Redis ở V2** nếu benchmark mở rộng multi-instance chứng minh cần shared cache / distributed rate limiting / waiting room.

## Consequences

- Kiến trúc V1 gọn nhẹ, dễ cô lập tác động của Atomic CAS + Indexing khi đo đạc.
- Có lý do kỹ thuật rõ ràng, định lượng để giải trình khi nào cần (và chưa cần) Redis.
