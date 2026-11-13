-- Full-Schema Historical Volume Seed for TicketFlashSale Benchmark
-- Usage: psql -v ON_ERROR_STOP=1 -v seed_scale=SMALL|FULL -f infra/ec2/seed-historical-volume.sql

\if :{?seed_scale}
\else
\set seed_scale SMALL
\endif

SELECT set_config('tfs.seed_scale', upper(:'seed_scale'), false);

DO $$
DECLARE
    v_scale text := current_setting('tfs.seed_scale');
    v_user_count integer;
    v_refresh_count integer;
    v_pub_count integer;
    v_soldout_count integer;
    v_ended_count integer;
    v_event_count integer;
    v_now timestamptz := now();
    v_organizer_id uuid := md5('hist-usr-1')::uuid;
BEGIN
    IF v_scale = 'FULL' THEN
        v_user_count := 100000; v_refresh_count := 200000;
        v_pub_count := 16; v_soldout_count := 24; v_ended_count := 940;
    ELSIF v_scale = 'SMALL' THEN
        v_user_count := 5000; v_refresh_count := 10000;
        v_pub_count := 1; v_soldout_count := 2; v_ended_count := 46;
    ELSE
        RAISE EXCEPTION 'Invalid seed_scale: %. Expected SMALL or FULL.', v_scale;
    END IF;

    v_event_count := v_pub_count + v_soldout_count + v_ended_count;

    IF EXISTS (SELECT 1 FROM events.venues WHERE id = '99000000-0000-0000-0000-000000000001'::uuid) THEN
        RAISE NOTICE 'Historical seed already present, skipping.';
        RETURN;
    END IF;

    RAISE NOTICE 'Starting TicketFlashSale historical seed (scale=%: % users, % events)...', v_scale, v_user_count, v_event_count;

    -- 1. identity.users
    INSERT INTO identity.users (
        id, access_failed_count, concurrency_stamp, created_at, email, email_confirmed,
        full_name, is_suspended, lockout_enabled, lockout_end, normalized_email, normalized_user_name,
        password_hash, phone_number, phone_number_confirmed, security_stamp, two_factor_enabled, updated_at, user_name
    )
    SELECT
        md5('hist-usr-' || i)::uuid, 0, md5('hist-cs-' || i), v_now - interval '180 days',
        'histuser' || i || '@benchmark.local', true, 'Historical User ' || i, false, true, NULL,
        'HISTUSER' || i || '@BENCHMARK.LOCAL', 'HISTUSER' || i, NULL, NULL, false,
        md5('hist-ss-' || i), false, NULL, 'histuser' || i
    FROM generate_series(1, v_user_count) AS i;

    -- 2. identity.refresh_tokens (2 per user, ~70% expired/revoked)
    INSERT INTO identity.refresh_tokens (
        id, created_at, expires_at, family_id, is_revoked,
        replaced_by_token_hash, revoked_at, revoked_reason, token_hash, user_id
    )
    SELECT
        md5('hist-rt-' || i)::uuid, v_now - interval '30 days',
        CASE WHEN (i % 10) < 7 THEN v_now - interval '1 day' ELSE v_now + interval '7 days' END,
        md5('hist-rtf-' || (((i - 1) / 2) + 1))::uuid, (i % 10) < 7, NULL,
        CASE WHEN (i % 10) < 7 THEN v_now - interval '5 days' ELSE NULL END,
        CASE WHEN (i % 10) < 7 THEN 'Rotated' ELSE NULL END,
        md5('hist-rt-a-' || i) || md5('hist-rt-b-' || i),
        md5('hist-usr-' || (((i - 1) / 2) + 1))::uuid
    FROM generate_series(1, v_refresh_count) AS i;

    -- 3. events.venues (9 historical venues)
    INSERT INTO events.venues (id, address, city, created_at, name, total_capacity, updated_at)
    SELECT
        ('99000000-0000-0000-0000-00000000000' || v_idx)::uuid,
        (100 * v_idx)::text || ' Benchmark Boulevard',
        (ARRAY['Ho Chi Minh City','Hanoi','Da Nang','Singapore','Bangkok','Tokyo','Seoul','Kuala Lumpur','Jakarta'])[v_idx],
        v_now - interval '365 days', 'Historical Arena ' || v_idx, 5000, NULL
    FROM generate_series(1, 9) AS v_idx;

    -- 4. events.sections (9 * 10 = 90 sections)
    INSERT INTO events.sections (id, capacity, created_at, description, display_order, name, updated_at, venue_id)
    SELECT
        md5('hist-sec-' || v_idx || '-' || s_idx)::uuid, 500, v_now - interval '365 days',
        'Historical benchmark section ' || s_idx, s_idx, 'Section-' || lpad(s_idx::text, 2, '0'),
        NULL, ('99000000-0000-0000-0000-00000000000' || v_idx)::uuid
    FROM generate_series(1, 9) AS v_idx CROSS JOIN generate_series(1, 10) AS s_idx;

    -- 5. events.seats (90 * 500 = 45,000 physical seats: 20 rows x 25 seats)
    INSERT INTO events.seats (id, created_at, row_label, seat_number, section_id, updated_at)
    SELECT
        md5('hist-seat-' || v_idx || '-' || s_idx || '-' || r_idx || '-' || seat_num)::uuid,
        v_now - interval '365 days', 'R' || lpad(r_idx::text, 2, '0'), seat_num,
        md5('hist-sec-' || v_idx || '-' || s_idx)::uuid, NULL
    FROM generate_series(1, 9) AS v_idx
    CROSS JOIN generate_series(1, 10) AS s_idx
    CROSS JOIN generate_series(1, 20) AS r_idx
    CROSS JOIN generate_series(1, 25) AS seat_num;

    -- Temp cache of sections 1..9 (4,500 seats/venue) for fast set-based generation
    CREATE TEMP TABLE _hist_venue_seats (
        venue_id uuid NOT NULL, slot_no integer NOT NULL, seat_id uuid NOT NULL, section_id uuid NOT NULL,
        section_name varchar(100) NOT NULL, row_label varchar(10) NOT NULL, seat_number integer NOT NULL,
        tier_name varchar(100) NOT NULL, unit_price numeric(18,2) NOT NULL,
        PRIMARY KEY (venue_id, slot_no)
    ) ON COMMIT DROP;

    INSERT INTO _hist_venue_seats
    SELECT
        ('99000000-0000-0000-0000-00000000000' || v_idx)::uuid,
        ((s_idx - 1) * 500 + (r_idx - 1) * 25 + seat_num)::integer,
        md5('hist-seat-' || v_idx || '-' || s_idx || '-' || r_idx || '-' || seat_num)::uuid,
        md5('hist-sec-' || v_idx || '-' || s_idx)::uuid,
        'Section-' || lpad(s_idx::text, 2, '0'), 'R' || lpad(r_idx::text, 2, '0'), seat_num,
        CASE WHEN s_idx <= 2 THEN 'VIP' WHEN s_idx <= 4 THEN 'Gold' WHEN s_idx <= 6 THEN 'Silver' ELSE 'Standard' END,
        CASE WHEN s_idx <= 2 THEN 250.00 WHEN s_idx <= 4 THEN 150.00 WHEN s_idx <= 6 THEN 90.00 ELSE 45.00 END
    FROM generate_series(1, 9) AS v_idx
    CROSS JOIN generate_series(1, 9) AS s_idx
    CROSS JOIN generate_series(1, 20) AS r_idx
    CROSS JOIN generate_series(1, 25) AS seat_num;
    CREATE INDEX ix_tmp_hist_venue_seats_seat ON _hist_venue_seats (venue_id, seat_id);

    -- 6. events.events
    CREATE TEMP TABLE _hist_events (
        e_idx integer PRIMARY KEY, id uuid NOT NULL, venue_id uuid NOT NULL, status varchar(30) NOT NULL,
        sale_start_at timestamptz NOT NULL, sale_end_at timestamptz NOT NULL, event_date timestamptz NOT NULL, created_at timestamptz NOT NULL
    ) ON COMMIT DROP;

    INSERT INTO _hist_events
    SELECT
        e_idx, md5('hist-evt-' || e_idx)::uuid,
        ('99000000-0000-0000-0000-00000000000' || (((e_idx - 1) % 9) + 1))::uuid,
        CASE WHEN e_idx <= v_pub_count THEN 'Published' WHEN e_idx <= (v_pub_count + v_soldout_count) THEN 'SoldOut' ELSE 'Ended' END,
        CASE WHEN e_idx <= v_pub_count THEN v_now + interval '7 days' WHEN e_idx <= (v_pub_count + v_soldout_count) THEN v_now - interval '10 days'
             ELSE (v_now - (((e_idx % 360) + 2) * interval '1 day')) - interval '30 days' END,
        CASE WHEN e_idx <= v_pub_count THEN v_now + interval '30 days' WHEN e_idx <= (v_pub_count + v_soldout_count) THEN v_now + interval '5 days'
             ELSE (v_now - (((e_idx % 360) + 2) * interval '1 day')) - interval '1 day' END,
        CASE WHEN e_idx <= v_pub_count THEN v_now + interval '35 days' WHEN e_idx <= (v_pub_count + v_soldout_count) THEN v_now + interval '10 days'
             ELSE v_now - (((e_idx % 360) + 2) * interval '1 day') END,
        v_now - interval '180 days'
    FROM generate_series(1, v_event_count) AS e_idx;

    INSERT INTO events.events (
        id, banner_url, category, created_at, description, event_date,
        organizer_id, sale_end_at, sale_start_at, status, title, updated_at, venue_id
    )
    SELECT
        e.id, NULL, (ARRAY['Concert','Sports','Symphony','Esports','Festival'])[((e.e_idx - 1) % 5) + 1],
        e.created_at, 'Synthetic historical benchmark dataset event #' || e.e_idx, e.event_date,
        v_organizer_id, e.sale_end_at, e.sale_start_at, e.status, 'Historical Benchmark Event #' || e.e_idx, NULL, e.venue_id
    FROM _hist_events e;

    -- 7. events.ticket_tiers (4 tiers per historical event)
    CREATE TEMP TABLE _hist_tiers (
        event_id uuid NOT NULL, tier_id uuid NOT NULL, name varchar(100) NOT NULL,
        price numeric(18,2) NOT NULL, color_code varchar(10) NOT NULL, PRIMARY KEY (event_id, name)
    ) ON COMMIT DROP;

    INSERT INTO _hist_tiers
    SELECT e.id, md5('hist-tier-' || e.e_idx || '-' || t.tier_name)::uuid, t.tier_name, t.price, t.color_code
    FROM _hist_events e
    CROSS JOIN (VALUES ('VIP',250.00::numeric(18,2),'#EF4444'),('Gold',150.00::numeric(18,2),'#F59E0B'),('Silver',90.00::numeric(18,2),'#3B82F6'),('Standard',45.00::numeric(18,2),'#10B981')) AS t(tier_name, price, color_code);

    INSERT INTO events.ticket_tiers (id, color_code, created_at, currency, event_id, name, price, updated_at)
    SELECT ht.tier_id, ht.color_code, v_now - interval '180 days', 'USD', ht.event_id, ht.name, ht.price, NULL FROM _hist_tiers ht;

    -- 8. booking.event_sale_windows
    INSERT INTO booking.event_sale_windows (event_id, created_at, currency, event_date, sale_end_at, sale_start_at, status, updated_at)
    SELECT e.id, e.created_at, 'USD', e.event_date, e.sale_end_at, e.sale_start_at, e.status, NULL FROM _hist_events e;

    -- 9. booking.orders (inserted BEFORE event_seats for fk_event_seats_orders_current_order_id)
    -- 9a. 1,500 Paid orders/event (7x1 + 7x2 + 4x3 + 2x4 = 41 seats per 20 orders => 3,075 Sold seats)
    INSERT INTO booking.orders (id, created_at, currency, event_id, expires_at, status, total_amount, updated_at, user_id)
    SELECT
        md5('hist-ord-' || e.e_idx || '-' || p.o_idx)::uuid,
        e.sale_start_at + (p.o_idx * interval '10 seconds'), 'USD', e.id,
        e.sale_start_at + (p.o_idx * interval '10 seconds') + interval '5 minutes', 'Paid', totals.total_amount,
        e.sale_start_at + (p.o_idx * interval '10 seconds') + interval '2 minutes',
        md5('hist-usr-' || (((e.e_idx * 1511 + p.o_idx) % v_user_count) + 1))::uuid
    FROM _hist_events e
    CROSS JOIN generate_series(1, 1500) AS p(o_idx)
    CROSS JOIN LATERAL (
        SELECT ((p.o_idx - 1) / 20) * 41 + CASE
            WHEN ((p.o_idx - 1) % 20) <= 6  THEN ((p.o_idx - 1) % 20)
            WHEN ((p.o_idx - 1) % 20) <= 13 THEN 7 + (((p.o_idx - 1) % 20) - 7) * 2
            WHEN ((p.o_idx - 1) % 20) <= 17 THEN 21 + (((p.o_idx - 1) % 20) - 14) * 3
            ELSE 33 + (((p.o_idx - 1) % 20) - 18) * 4 END + 1 AS slot_start,
            CASE WHEN ((p.o_idx - 1) % 20) <= 6 THEN 1 WHEN ((p.o_idx - 1) % 20) <= 13 THEN 2
                 WHEN ((p.o_idx - 1) % 20) <= 17 THEN 3 ELSE 4 END AS seat_cnt
    ) AS rng
    CROSS JOIN LATERAL (
        SELECT SUM(CASE WHEN gs <= 1000 THEN 250.00 WHEN gs <= 2000 THEN 150.00 WHEN gs <= 3000 THEN 90.00 ELSE 45.00 END)::numeric(18,2) AS total_amount
        FROM generate_series(rng.slot_start, rng.slot_start + rng.seat_cnt - 1) AS gs
    ) AS totals
    WHERE e.status IN ('SoldOut', 'Ended');

    -- 9b. 500 non-Paid orders/event (300 Expired, 160 Cancelled, 40 Refunded)
    INSERT INTO booking.orders (id, created_at, currency, event_id, expires_at, status, total_amount, updated_at, user_id)
    SELECT
        md5('hist-ord-' || e.e_idx || '-' || (1500 + n_idx))::uuid,
        e.sale_start_at + ((1500 + n_idx) * interval '10 seconds'), 'USD', e.id,
        e.sale_start_at + ((1500 + n_idx) * interval '10 seconds') + interval '5 minutes',
        CASE WHEN n_idx <= 300 THEN 'Expired' WHEN n_idx <= 460 THEN 'Cancelled' ELSE 'Refunded' END, 90.00,
        e.sale_start_at + ((1500 + n_idx) * interval '10 seconds') + interval '6 minutes',
        md5('hist-usr-' || (((e.e_idx * 1511 + 1500 + n_idx) % v_user_count) + 1))::uuid
    FROM _hist_events e CROSS JOIN generate_series(1, 500) AS n_idx
    WHERE e.status IN ('SoldOut', 'Ended');

    -- 10. booking.event_seats (4,500 seats/event; slots 1..3075 Sold, 3076..4500 Available)
    INSERT INTO booking.event_seats (
        id, created_at, current_order_id, event_id, held_until, owner_user_id,
        row_label, seat_id, seat_number, section_id, section_name, status, ticket_tier_id, tier_name, unit_price, updated_at
    )
    SELECT
        md5('hist-es-' || e.e_idx || '-' || vs.slot_no)::uuid, e.created_at,
        CASE WHEN e.status IN ('SoldOut','Ended') AND vs.slot_no <= 3075 THEN md5('hist-ord-' || e.e_idx || '-' || inv.o_idx)::uuid ELSE NULL END,
        e.id, NULL,
        CASE WHEN e.status IN ('SoldOut','Ended') AND vs.slot_no <= 3075 THEN md5('hist-usr-' || (((e.e_idx * 1511 + inv.o_idx) % v_user_count) + 1))::uuid ELSE NULL END,
        vs.row_label, vs.seat_id, vs.seat_number, vs.section_id, vs.section_name,
        CASE WHEN e.status IN ('SoldOut','Ended') AND vs.slot_no <= 3075 THEN 'Sold' ELSE 'Available' END,
        ht.tier_id, vs.tier_name, vs.unit_price,
        CASE WHEN e.status IN ('SoldOut','Ended') AND vs.slot_no <= 3075 THEN e.sale_start_at + (inv.o_idx * interval '10 seconds') + interval '2 minutes' ELSE NULL END
    FROM _hist_events e
    JOIN _hist_venue_seats vs ON vs.venue_id = e.venue_id
    JOIN _hist_tiers ht ON ht.event_id = e.id AND ht.name = vs.tier_name
    CROSS JOIN LATERAL (
        SELECT ((vs.slot_no - 1) / 41) * 20 + CASE
            WHEN ((vs.slot_no - 1) % 41) <= 6  THEN ((vs.slot_no - 1) % 41)
            WHEN ((vs.slot_no - 1) % 41) <= 20 THEN 7 + (((vs.slot_no - 1) % 41) - 7) / 2
            WHEN ((vs.slot_no - 1) % 41) <= 32 THEN 14 + (((vs.slot_no - 1) % 41) - 21) / 3
            ELSE 18 + (((vs.slot_no - 1) % 41) - 33) / 4 END + 1 AS o_idx
    ) AS inv;

    -- 11. booking.order_items (11a: Paid 1-1 with Sold seats; 11b: non-Paid slots 3076..4075)
    INSERT INTO booking.order_items (id, created_at, event_seat_id, order_id, seat_label, section_name, tier_name, unit_price, updated_at)
    SELECT md5('hist-oi-' || es.id::text)::uuid, COALESCE(es.updated_at, es.created_at), es.id, es.current_order_id,
           es.row_label || '-' || es.seat_number::text, es.section_name, es.tier_name, es.unit_price, NULL
    FROM booking.event_seats es JOIN _hist_events e ON e.id = es.event_id WHERE es.status = 'Sold';

    INSERT INTO booking.order_items (id, created_at, event_seat_id, order_id, seat_label, section_name, tier_name, unit_price, updated_at)
    SELECT md5('hist-oi-np-' || es.id::text)::uuid,
           e.sale_start_at + ((1500 + (((vs.slot_no - 3076) / 2) + 1)) * interval '10 seconds'), es.id,
           md5('hist-ord-' || e.e_idx || '-' || (1500 + (((vs.slot_no - 3076) / 2) + 1)))::uuid,
           es.row_label || '-' || es.seat_number::text, es.section_name, es.tier_name, es.unit_price, NULL
    FROM _hist_events e
    JOIN _hist_venue_seats vs ON vs.venue_id = e.venue_id AND vs.slot_no BETWEEN 3076 AND 4075
    JOIN booking.event_seats es ON es.event_id = e.id AND es.seat_id = vs.seat_id
    WHERE e.status IN ('SoldOut', 'Ended');

    -- 12. booking.tickets (1-1 for Paid orders: 85% Used, 15% Issued)
    INSERT INTO booking.tickets (id, checked_in_at, created_at, event_id, event_seat_id, order_id, qr_payload, status, ticket_code, updated_at, user_id)
    SELECT
        md5('hist-tkt-id-' || es.id::text)::uuid,
        CASE WHEN ((('x' || substr(md5('hist-tkt-st-' || es.id::text), 1, 7))::bit(28)::int) % 100) < 85 THEN e.event_date - interval '30 minutes' ELSE NULL END,
        COALESCE(es.updated_at, es.created_at), es.event_id, es.id, es.current_order_id,
        'TFS1:' || es.id::text || ':' || md5('hist-qr-' || es.id::text),
        CASE WHEN ((('x' || substr(md5('hist-tkt-st-' || es.id::text), 1, 7))::bit(28)::int) % 100) < 85 THEN 'Used' ELSE 'Issued' END,
        'HIST-' || upper(substr(md5('hist-tkt-' || es.id::text), 1, 20)), NULL, es.owner_user_id
    FROM booking.event_seats es JOIN _hist_events e ON e.id = es.event_id WHERE es.status = 'Sold';

    -- 13. payments.payment_transactions (primary + Failed retry on every 10th Paid order)
    INSERT INTO payments.payment_transactions (id, amount, created_at, currency, failure_reason, order_id, provider, provider_transaction_id, status, updated_at, user_id)
    SELECT
        md5('hist-pay-' || o.id::text)::uuid, o.total_amount, o.created_at + interval '1 minute', o.currency,
        CASE WHEN o.status IN ('Expired','Cancelled') THEN 'Payment timeout or cancelled by user' ELSE NULL END,
        o.id, 'MockPay',
        CASE WHEN o.status IN ('Paid','Refunded') THEN 'hist-tx-' || substr(md5('hist-ptx-' || o.id::text), 1, 24) ELSE NULL END,
        CASE o.status WHEN 'Paid' THEN 'Succeeded' WHEN 'Refunded' THEN 'Refunded' ELSE 'Failed' END,
        o.updated_at, o.user_id
    FROM booking.orders o JOIN _hist_events e ON e.id = o.event_id;

    INSERT INTO payments.payment_transactions (id, amount, created_at, currency, failure_reason, order_id, provider, provider_transaction_id, status, updated_at, user_id)
    SELECT md5('hist-pay-retry-' || o.id::text)::uuid, o.total_amount, o.created_at + interval '30 seconds', o.currency,
           'Transient gateway timeout', o.id, 'MockPay', NULL, 'Failed', NULL, o.user_id
    FROM _hist_events e CROSS JOIN generate_series(10, 1500, 10) AS p(o_idx)
    JOIN booking.orders o ON o.id = md5('hist-ord-' || e.e_idx || '-' || p.o_idx)::uuid
    WHERE e.status IN ('SoldOut', 'Ended');

    RAISE NOTICE 'Historical seed completed successfully.';
END $$;

VACUUM ANALYZE;

SELECT table_name, row_count, pg_size_pretty(pg_database_size(current_database())) AS db_size
FROM (
    SELECT 'identity.users' AS table_name, COUNT(*) AS row_count FROM identity.users
    UNION ALL SELECT 'identity.refresh_tokens', COUNT(*) FROM identity.refresh_tokens
    UNION ALL SELECT 'events.venues', COUNT(*) FROM events.venues
    UNION ALL SELECT 'events.sections', COUNT(*) FROM events.sections
    UNION ALL SELECT 'events.seats', COUNT(*) FROM events.seats
    UNION ALL SELECT 'events.events', COUNT(*) FROM events.events
    UNION ALL SELECT 'events.ticket_tiers', COUNT(*) FROM events.ticket_tiers
    UNION ALL SELECT 'booking.event_sale_windows', COUNT(*) FROM booking.event_sale_windows
    UNION ALL SELECT 'booking.orders', COUNT(*) FROM booking.orders
    UNION ALL SELECT 'booking.event_seats', COUNT(*) FROM booking.event_seats
    UNION ALL SELECT 'booking.order_items', COUNT(*) FROM booking.order_items
    UNION ALL SELECT 'booking.tickets', COUNT(*) FROM booking.tickets
    UNION ALL SELECT 'payments.payment_transactions', COUNT(*) FROM payments.payment_transactions
) AS stats
ORDER BY table_name;
