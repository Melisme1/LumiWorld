-- Local AdminQA only. Add fictional data once. Never touch a pre-existing player's balance.
do $$
declare
  lime uuid := gen_random_uuid();
  mint uuid := gen_random_uuid();
  o uuid := gen_random_uuid();
  m uuid := gen_random_uuid();
  tr uuid := gen_random_uuid();
begin
  if current_database() !~ '^a01_[0-9a-f]{32}$' or current_user<>'lumi_qa' or inet_server_port()<>55484 then
    raise exception 'AdminQA only';
  end if;
  if exists(select 1 from players where username_normalized='qagemlime') then return; end if;
  insert into players(id,username,username_normalized,display_name,password_hash) values
    (lime,'qaGemLime','qagemlime','Lime · QA',''),(mint,'qaGemMint','qagemmint','Mint · QA','');
  insert into payment_orders(id,order_code,player_id,package_id,gems,amount_vnd,provider,status,created_at,expires_at,
    paid_at,payment_environment,provider_txn_id,last_callback) values
   (o,'QA-LIME-01',lime,'gems_55',55,50000,'vnpay','Paid',now()-interval '3 hours',now()-interval '160 minutes',
     now()-interval '175 minutes','sandbox','vnpay:TEST-DO-NOT-DISPLAY-3321',jsonb_build_object('source','return-signed','vnp_ResponseCode','00','vnp_TransactionStatus','00','vnp_SecureHash','NOT_PUBLIC')),
   (gen_random_uuid(),'QA-MINT-02',mint,'gems_20',20,20000,'vnpay','Paid',now()-interval '2 hours',now()-interval '100 minutes',
     now()-interval '119 minutes','sandbox','vnpay:TEST-MINT-5591',jsonb_build_object('source','querydr','raw','{"vnp_ResponseCode":"00","vnp_TransactionStatus":"00","vnp_SecureHash":"NOT_PUBLIC"}')),
   (gen_random_uuid(),'QA-MINT-03',mint,'gems_115',115,100000,'vnpay','Paid',now()-interval '1 hour',now()-interval '40 minutes',
     now()-interval '55 minutes','sandbox','vnpay:TEST-MINT-1451',jsonb_build_object('source','ipn','vnp_ResponseCode','00','vnp_TransactionStatus','00'));
  insert into gem_wallets(player_id,balance) values(lime,154),(mint,110);
  insert into gem_ledger(player_id,delta,balance_after,reason,order_id,at)
    values (lime,55,155,'topup',o,now()-interval '175 minutes'),
           (lime,4,159,'achievement',null,now()-interval '100 minutes'),
           (lime,-5,154,'spend',null,now()-interval '80 minutes'),
           (mint,111,111,'topup',(select id from payment_orders where order_code='QA-MINT-03'),now()-interval '55 minutes');
  insert into listings(id,seller_id,buyer_id,resource_id,amount,price_coins,status,created_at,expires_at,sold_at,closed_at)
    values(m,lime,mint,'card.creature_capybara',2,120,'Sold',now()-interval '2 hours',now()+interval '1 day',now()-interval '60 minutes',now()-interval '60 minutes');
  insert into card_trades(id,from_player,to_player,offer_card_id,offer_count,request_card_id,request_count,status,created_at,expires_at,resolved_at)
    values(tr,mint,lime,'card.creature_otter',2,'card.creature_fox',1,'Accepted',now()-interval '150 minutes',now()+interval '72 hours',now()-interval '1 hour');
  insert into action_log(player_id,action,details,at) values
    (lime,'market.list',jsonb_build_object('listingId',m),now()-interval '2 hours'),
    (mint,'market.buy',jsonb_build_object('listingId',m,'fee',6,'priceCoins',120),now()-interval '60 minutes'),
    (mint,'trade.offer',jsonb_build_object('tradeId',tr),now()-interval '150 minutes'),
    (lime,'trade.accepted',jsonb_build_object('tradeId',tr),now()-interval '1 hour');
end $$;
