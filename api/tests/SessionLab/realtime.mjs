import {strict as check} from "node:assert";
import {randomUUID} from "node:crypto";
// Only run against the two endpoints of the isolated session lab.
const base='http://127.0.0.1:18084';
check.equal((await (await fetch('http://127.0.0.1:18085/session-lab.txt')).text()).trim(),'local-s1');
check.equal((await (await fetch(base+'/health')).json()).instance,'stage-s1-18084');
async function call(token,path,method="GET",body,expected=0){
 const res=await fetch(base+'/api/v1/'+path,{method,headers:{
   'Content-Type':typeof body==='string'?'text/plain':'application/json',
   ...(token?{Authorization:'Bearer '+token}:{}),'Idempotency-Key':randomUUID()
 },body:typeof body==='string'?body:JSON.stringify(body),signal:AbortSignal.timeout(16000)});
 const raw=await res.text();let json;try{json=JSON.parse(raw)}catch{}
 if(expected?res.status!==expected:!res.ok)throw Error(method+' '+path.split('?')[0]+' '+res.status+' '+(json?.code||''));
 return json??raw;
}
const post=(t,p,b={})=>call(t,p,'POST',b);
async function account(){
 const username='rt'+randomUUID().replaceAll('-','').slice(0,12),password='Qa!7'+randomUUID().slice(0,16);
 const web=await post(null,'auth/register',{username,password,confirmPassword:password,birthYear:2000,acceptTerms:true});
 const grant=await post(null,'auth/game/login',{username,password});
 const game=await post(grant.accessToken,'auth/game/start');
 return {t:game.accessToken,id:game.playerId,web:web.accessToken};
}
const a=await account(),b=await account();
const endpoint='inbox/live';
await call(null,endpoint+'/negotiate?negotiateVersion=1','POST',{},401);
await call(a.web,endpoint+'/negotiate?negotiateVersion=1','POST',{},403);
console.log('PASS blocked guest and web');
async function live(t){
 const meta=await post(t,endpoint+'/negotiate?negotiateVersion=1');
 check.ok(meta.connectionToken);
 const url=endpoint+'?id='+encodeURIComponent(meta.connectionToken);
 await call(t,url);await post(t,url,'{"protocol":"json","version":1}\x1e');
 const hello=await call(t,url);
 check.equal(hello,'{}\x1e');
 const next=async (event,owner)=>{
    const start=performance.now();
    while(performance.now()-start<4500){
      const raw=await call(t,url);
      for(const line of raw.split('\x1e').filter(Boolean)){
        const msg=JSON.parse(line);
        if(msg.target===event && (!owner||msg.arguments[0]===owner))return Math.round(performance.now()-start);
      }
    }
    throw Error('missing '+event);
 };
 return {next,url};
}
const stream=await live(b.t);
console.log('PASS SignalR handshake');
const w={version:1,tiles:[{q:0,r:0,model:'Tile_Leafwood_Lush',hidden:'never'}],placements:[{cardID:'Leafwood',q:0,r:0,placementId:'never'}],private:'never'};
const save=(baseRevision,score)=>call(a.t,'saves/me','PUT',{baseRevision,world:w,economy:{version:4,coins:12345},islandScore:score,islandRegion:'starter'});
const shared='worlds/'+a.id;
check.equal((await save(0,1)).sharing,'private');await call(b.t,shared,'GET',undefined,404);
let wait=stream.next('Island',a.id);
await call(a.t,'worlds/me','PUT',{version:1,score:1,tiles:[{q:0,r:0}],placements:[]}); await wait;
wait=stream.next('Island',a.id);
check.equal((await save(1,42)).sharing,'updated');
console.log('PASS public island notification',await wait,'ms');
const data=await call(b.t,shared);check.equal(data.score,42);check.equal(data.snapshot.placements[0].cardID,'Leafwood');
check.ok(!JSON.stringify(data).includes('never')&&!JSON.stringify(data).includes('12345'));
check.equal((await save(2,42)).sharing,'unchanged');
await call(a.t,'worlds/me','DELETE');
check.equal((await save(3,50)).sharing,'private'); await call(b.t,shared,'GET',undefined,404);
console.log('PASS private data omitted, unchanged view skipped, Remove persists');
wait=stream.next('Inbox');
const trade=await post(a.t,'trades',{toPlayerId:b.id,offerCardId:'card.creature_fox',offerCount:1,requestCardId:'card.creature_deer',requestCount:1});
console.log('PASS offer',await wait,'ms');
const streamA=await live(a.t);wait=streamA.next('Inbox');
await post(b.t,'trades/'+trade.id+'/accept');
console.log('PASS accept',await wait,'ms');
check.ok((await call(a.t,'inbox')).items.some(i=>i.kind==='TradeReceived'));
wait=stream.next('Market');
const lot=await post(a.t,'market/listings',{resourceId:'wood',amount:10,priceCoins:50});
console.log('PASS market listing',await wait,'ms');
wait=streamA.next('Inbox');await post(b.t,'market/listings/'+lot.id+'/buy');
console.log('PASS proceeds',await wait,'ms');
check.ok((await call(a.t,'inbox')).items.some(i=>i.kind==='CoinsFromSale'));
await post(b.t,'auth/logout-current');await call(b.t,stream.url,'GET',undefined,401);
console.log('PASS revoked session cannot poll');
