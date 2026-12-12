-- New orders store their own environment. Do not guess the gateway of a historical order.
alter table payment_orders add column payment_environment text not null default 'unknown'
  check (payment_environment in ('sandbox','live','unknown'));
create index payment_paid_at on payment_orders(paid_at desc) where status='Paid';
create index payment_created_at on payment_orders(created_at desc);
create index market_audit_listing on action_log ((details->>'listingId'),at) where action like 'market.%';
create index trade_audit_trade on action_log ((details->>'tradeId'),at) where action like 'trade.%';

-- gem_ledger.order_id is unique. A row can have more than one issue.
create view admin_order_checks as
select o.id,o.order_code,o.player_id,p.username,o.package_id,o.provider,o.payment_environment,
       o.status,o.amount_vnd,o.gems,o.created_at,o.paid_at,o.expires_at,o.closed_at,
       l.id as ledger_id,l.delta,l.balance_after,l.at as ledger_at,l.reason as ledger_reason,
       lp.username as ledger_owner,
       array_remove(array[
         case when o.status='Paid' and l.id is null then 'missing' end,
         case when l.id is not null and (o.status<>'Paid' or l.player_id<>o.player_id or l.reason<>'topup') then 'mismatch' end,
         case when l.id is not null and l.delta<>o.gems then 'amount' end,
         case when o.status='Pending' and o.expires_at<=statement_timestamp() then 'overdue' end,
         case when (o.status='Paid')<>(o.paid_at is not null) then 'timestamp' end
       ],null) as issues
from payment_orders o join players p on p.id=o.player_id
left join gem_ledger l on l.order_id=o.id left join players lp on lp.id=l.player_id;

-- Reconstruct opening funds from the first recorded post-balance. Never equate total top-ups with the wallet.
-- Ledger IDs reflect writes under the wallet lock, unlike the transaction start timestamp.
create view admin_wallet_checks as
with entries as (
  select l.player_id,l.id,l.delta,l.reason,l.balance_after,l.order_id,
    lag(l.balance_after) over(partition by l.player_id order by l.id) as previous
  from gem_ledger l
), totals as (
  select player_id, count(*) as entries,
    max(balance_after::numeric-delta) filter(where previous is null) as opening,
    sum(delta) as net,
    coalesce(sum(delta) filter(where reason='topup'),0) as topups,
    coalesce(sum(delta) filter(where reason='achievement'),0) as rewards,
    coalesce(sum(delta) filter(where reason='spend'),0) as spending,
    coalesce(sum(delta) filter(where reason='admin'),0) as adjustments,
    count(*) filter(where previous::numeric+delta<>balance_after) as breaks,
    count(*) filter(where reason='topup' and order_id is null) as orphaned
  from entries group by player_id
)
select p.id as player_id,p.username,w.balance,t.opening,t.net,t.opening+t.net as expected,
       t.topups,t.rewards,t.spending,t.adjustments,coalesce(t.entries,0) as entries,
       t.breaks,t.orphaned,
       array_remove(array[
         case when w.balance is null then 'wallet_missing' end,
         case when t.entries is null then 'no_ledger' end,
         case when t.opening<0 then 'opening' end,
         case when t.breaks>0 then 'chain' end,
         case when t.orphaned>0 then 'orphan' end,
         case when w.balance<>t.opening+t.net then 'balance' end
       ],null) as issues
from gem_wallets w full join totals t on t.player_id=w.player_id
join players p on p.id=coalesce(w.player_id,t.player_id);

revoke all on admin_order_checks,admin_wallet_checks from public,lumi_report;
grant select on admin_order_checks,admin_wallet_checks to lumi_app;
