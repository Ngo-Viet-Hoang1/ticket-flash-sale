# ADR-0006: Thực nghiệm Fixed Resource Budget và xử lý Post-Payment đồng bộ idempotent ở V1

- **Trạng thái:** Accepted
- **Ngày:** 2026-12-09

## Context

Mục tiêu đồ án là đánh giá khoa học hiệu quả của kiểm soát đồng thời (V0 vs V1) và tính đúng đắn hệ thống khi tải tăng đột biến, đồng thời xử lý giao dịch thanh toán có thể gửi webhook lặp lại hoặc đến trễ sau khi hết hạn giữ chỗ.

## Options Considered

1. **Scale ngang nhiều instance khi benchmark V0 vs V1:** Làm thay đổi ngân sách tài nguyên và không giải quyết nút cổ chai khóa hàng (row lock contention) nếu nhiều instance cùng đâm vào 1 ghế nóng.
2. **Đẩy ngay sang RabbitMQ + Outbox ở V1:** Tăng phức tạp vận hành trước khi chứng minh được luồng cốt lõi chạy đúng 100%.
3. **Fixed Resource Budget (1 API + 1 PostgreSQL giới hạn CPU/RAM cố định) + Post-Payment đồng bộ Idempotent ở V1:** Đảm bảo so sánh V0 vs V1 công bằng tuyệt đối; xử lý webhook theo chuẩn idempotent (`UNIQUE(provider, provider_event_id)`) và giữ bất biến `oversell_count = 0` bằng compensation `REFUND_REQUIRED` khi webhook trễ gặp ghế đã thuộc người khác.

## Decision

- Mọi thực nghiệm đối chứng **V0 vs V1** chạy trên **Fixed Resource Budget (single instance)** với k6 + Prometheus/Grafana + SQL Correctness Oracle.
- V1 xử lý **Post-Payment đồng bộ và idempotent** qua ranh giới `Payments ↔ Booking`; V2 có thể nâng cấp phần phát hành sự kiện sang EF Core Transactional Outbox / RabbitMQ mà không đổi nghiệp vụ lõi.

## Consequences

- Kết quả benchmark V0 vs V1 có độ tin cậy khoa học cao, kiểm soát chặt biến số phần cứng.
- Quy trình thanh toán dễ kiểm thử (`duplicate webhook`, `late webhook -> REFUND_REQUIRED`), ít điểm gãy và luôn giữ `oversell_count = 0`.
