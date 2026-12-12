-- Illustrative history for a fresh A2 QA copy only. Player count and payment/ledger state stay intact.
do $$ begin
 if current_database() !~ '^a01_[0-9a-f]{32}$' or inet_server_port()<>55484
 or not exists (select 1 from players where username='demoAdminA')
 or exists(select 1 from action_log where action='qa.dashboard') then raise exception 'Not a fresh QA copy'; end if;
end $$;
with numbered as (select id,row_number() over(order by created_at,id) n from players)
update players p set created_at=(date_trunc('day',now(),'Asia/Ho_Chi_Minh') - interval '1 day'*
  (case when n<=14 then 100-n when n<=18 then 30-n when n<=20 then 6 when n<=23 then 5 when n=24 then 4 when n<=28 then 3 when n<=30 then 2 else 1 end))+interval '1 hour'
from numbered f where p.id=f.id;
with days as (select d,date_trunc('day',now(),'Asia/Ho_Chi_Minh')-interval '1 day'*d+interval '10 hours' as ts from generate_series(1,89) d),
visits as (select p.id,ts,d,row_number() over(partition by d order by md5(p.id::text||d::text)) n from players p cross join days where p.created_at<ts and p.role='player')
insert into action_log(player_id,at,action) select id,ts,'qa.dashboard' from visits where n<=case when d<7 then (array[17,20,12,15,10,7])[d] else 4+(d*7%9) end;
update players set display_name='Người chơi LumiWorld có tên hiển thị rất dài' where username='demoHidden';
