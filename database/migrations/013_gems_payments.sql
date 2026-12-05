-- Gem: tiền tệ chỉ có được qua nạp tiền (sandbox VNPay / SePay). Server giữ số dư, không nằm trong save.
-- Gói nạp do server định giá; client chỉ gửi mã gói. Gem chỉ được cộng ở một chỗ (GemCredit) khi đơn Paid.

create table gem_packages (
    id          text primary key,
    name        text not null,
    gems        int not null check (gems > 0),
    bonus_gems  int not null default 0 check (bonus_gems >= 0),
    price_vnd   int not null check (price_vnd >= 1000),
    active      boolean not null default true,
    sort_order  int not null default 0,
    updated_at  timestamptz not null default now()
);

-- Bảng giá tạm (admin chỉnh sau)
insert into gem_packages (id, name, gems, bonus_gems, price_vnd, sort_order) values
    ('gems_20',   'Handful of Gems', 20,   0,   20000,   1),
    ('gems_55',   'Pouch of Gems',   50,   5,   50000,   2),
    ('gems_115',  'Bag of Gems',     100,  15,  100000,  3),
    ('gems_240',  'Box of Gems',     200,  40,  200000,  4),
    ('gems_625',  'Chest of Gems',   500,  125, 500000,  5),
    ('gems_1300', 'Vault of Gems',   1000, 300, 1000000, 6)
on conflict (id) do nothing;

create table gem_wallets (
    player_id  uuid primary key references players (id) on delete cascade,
    balance    bigint not null default 0 check (balance >= 0),
    updated_at timestamptz not null default now()
);

create table payment_orders (
    id              uuid primary key,
    order_code      text not null unique,               -- vnp_TxnRef / order_invoice_number
    player_id       uuid not null references players (id) on delete cascade,
    package_id      text not null references gem_packages (id),
    gems            int not null check (gems > 0),       -- chốt lúc tạo đơn (gói đổi giá sau cũng không ảnh hưởng)
    amount_vnd      int not null check (amount_vnd > 0),
    provider        text not null check (provider in ('vnpay', 'sepay')),
    status          text not null default 'Pending'
                    check (status in ('Pending', 'Paid', 'Failed', 'Cancelled', 'Expired')),
    provider_txn_id text unique,                         -- mã giao dịch phía kênh, chống cộng hai lần
    pay_ticket_hash text,                                -- vé dùng một lần để mở trang /topup/pay từ game
    ticket_expires_at timestamptz,
    created_at      timestamptz not null default now(),
    expires_at      timestamptz not null,
    paid_at         timestamptz,
    closed_at       timestamptz,
    last_callback   jsonb                                -- dữ liệu kênh gửi về lần cuối, để đối soát
);

create index payment_orders_player on payment_orders (player_id, created_at desc);
create index payment_orders_pending on payment_orders (status, expires_at) where status = 'Pending';

-- Sổ cái chỉ thêm: mọi thay đổi số Gem đều có một dòng ở đây
create table gem_ledger (
    id            bigserial primary key,
    player_id     uuid not null references players (id) on delete cascade,
    delta         bigint not null,
    balance_after bigint not null check (balance_after >= 0),
    reason        text not null check (reason in ('topup', 'spend', 'admin')),
    order_id      uuid unique references payment_orders (id),
    at            timestamptz not null default now()
);

create index gem_ledger_player on gem_ledger (player_id, at desc);

-- Hộp thư báo đã cộng Gem (game hiện thông báo, cập nhật HUD)
alter table inbox_items drop constraint inbox_items_kind_check;
alter table inbox_items add constraint inbox_items_kind_check check (kind in (
    'System', 'CoinsFromSale', 'ItemsBought', 'ItemsReturned', 'Obstacle',
    'TradeOffered', 'TradeReceived', 'TradeReturned', 'GemsPurchased'));

-- Tham số: hạn thanh toán, số đơn đang chờ tối đa mỗi người
insert into game_config (key, value) values
    ('payment.orderMinutes', '15'),
    ('payment.maxPendingOrders', '5')
on conflict (key) do nothing;

-- Báo cáo: đơn nạp theo ngày và kênh (giờ Việt Nam)
create view report_payments_daily as
select (created_at at time zone 'Asia/Ho_Chi_Minh')::date as day,
       provider,
       count(*)                                         as orders,
       count(*) filter (where status = 'Paid')          as paid,
       coalesce(sum(amount_vnd) filter (where status = 'Paid'), 0) as revenue_vnd,
       coalesce(sum(gems) filter (where status = 'Paid'), 0)       as gems_sold
from payment_orders
group by 1, 2;

grant select on report_payments_daily to lumi_report;
