import assert from 'node:assert/strict';
import {sites,validate,switchSite,reconcile,tunnelOrigin} from '../../../database/scripts/routes.mjs';
const target='https://lumi-test.trycloudflare.com',version={id:'00000000-0000-0000-0000-000000000001'};
const probe=async()=>{};
function sample(s){
  return {routes:[
    {id:s.block,name:'LumiPrivate',enabled:true,srcSyntax:'regex',route:{src:'^/(admin|api/v1/admin|swagger)(/.*)?$',status:404}},
    {id:s.id,name:s.rule,enabled:true,srcSyntax:'regex',route:{src:s.pattern,headers:{'Cache-Control':'private, no-store'},status:503}}]};
}
for(const s of Object.values(sites)){
  for(const mutate of [
    x=>x.routes.reverse(),x=>x.routes[0].enabled=false,x=>x.routes[1].staged=true,
    x=>x.routes[1].route.src='.*',x=>x.routes[1].route.transforms=[{}],x=>x.routes.push(x.routes[0])
  ]){
    const x=sample(s);mutate(x);assert.throws(()=>validate(s,x));
  }
  console.log('PASS private guard / order / existing draft / unknown changes',s.name);
  let promotions=0;
  function fake(_,command,path,...args){
    if(command==='routes'){
      const x=sample(s);
      if(args.includes('--diff')){
        x.version=version;
        x.routes[1].action='~';
        delete x.routes[1].route.status;
        x.routes[1].route.dest=target+'/$1';
      }
      return x;
    }
    if(path.endsWith('versions?teamId=team_QuJ6plOY7uC4BIHRG9FlfJaE'))promotions++;
    return {version};
  }
  await assert.rejects(switchSite(s,target,'qa',()=>{throw Error('CLI_FAILED')},probe),/CLI_FAILED/);
  await assert.rejects(switchSite(s,target,'qa',fake,async()=>{throw Error('INSTANCE_MISMATCH')}),/INSTANCE_MISMATCH/);
  await assert.rejects(switchSite(s,target,'qa',(...args)=>{
    const result=fake(...args);
    if(args.includes('--diff'))result.routes[0].action='~';
    return result;
  },probe));
  assert.equal(promotions,0);
  console.log('PASS expired CLI / instance mismatch / unexpected diff never publish',s.name);
  await switchSite(s,target,'qa',fake,probe);
  assert.equal(promotions,1);
  if(s===sites.api){
    const legacy=s.pattern.replace('map|regions|search|','map|search|');
    assert.notEqual(legacy,s.pattern);
    const existing=(src,staged=s.pattern)=>(...args)=>{
      const result=fake(...args);
      if(result.routes){
        const route=result.routes[1].route;
        delete route.status;
        route.dest=target+'/$1';
        route.src=args.includes('--diff')?staged:src;
      }
      return result;
    };
    await assert.rejects(switchSite(s,target,'qa',existing(legacy+'|.*'),probe),/RULE_CHANGED/);
    await assert.rejects(switchSite(s,target,'qa',existing(legacy,legacy),probe),/RULE_CHANGED/);
    assert.equal(promotions,1);
    await switchSite(s,target,'qa',existing(legacy),probe);
    await switchSite(s,target,'qa',existing(s.pattern),probe);
    assert.equal(promotions,2);
    console.log('PASS upgrade only known player rule / unchanged target / strict staged diff');
  }
  const changes=[];
  await assert.rejects(reconcile(s,target,'qa',async(_,to)=>changes.push(to),async(_,to)=>{if(to)throw Error('health failed')}));
  assert.deepEqual(changes,[target,null]);
  console.log('PASS verified snapshot only / failure returns to 503',s.name);
}
for(const ok of ['https://lumi-test.trycloudflare.com','https://origin.lumiworld.id.vn'])assert(tunnelOrigin.test(ok));
for(const bad of ['http://origin.lumiworld.id.vn','https://lumiworld.id.vn','https://www.lumiworld.id.vn','https://api.lumiworld.id.vn',
  'https://x.origin.lumiworld.id.vn','https://origin.lumiworld.id.vn.evil.com','https://origin.lumiworld.id.vn/','https://origin-lumiworld.id.vn',
  'https://origin.lumiworld.id.vn:8443','https://ORIGIN.lumiworld.id.vn','https://evil.com/origin.lumiworld.id.vn','https://lumi-test.trycloudflare.com.evil.com'])
  assert(!tunnelOrigin.test(bad),bad);
for(const s of Object.values(sites)){
  const named=sample(s);
  delete named.routes[1].route.status;
  named.routes[1].route.dest='https://origin.lumiworld.id.vn/$1';
  assert.equal(validate(s,named).dest,'https://origin.lumiworld.id.vn/$1');
  for(const dest of ['https://api.lumiworld.id.vn/$1','https://origin.lumiworld.id.vn/x','https://origin.lumiworld.id.vn.evil.com/$1','https://origin.lumiworld.id.vn']){
    const x=sample(s);
    delete x.routes[1].route.status;
    x.routes[1].route.dest=dest;
    assert.throws(()=>validate(s,x),/BAD_TARGET/);
  }
  // The default probe rejects any other host before it contacts the network or Vercel.
  await assert.rejects(switchSite(s,'https://api.lumiworld.id.vn','0'.repeat(32),()=>sample(s)),/INVALID_TUNNEL/);
}
console.log('PASS named tunnel accepts exactly origin.lumiworld.id.vn');
const pattern=new RegExp(sites.api.pattern);
for(const path of ['admin','swagger','api/v1/admin/me','api/v1/auth/admin-transfer','topup/pay','api/v1/inbox/dev-item','api/v1/payments/anything','api/v1/worlds/../admin','api/v1/worlds/regions/extra','api/v1/site/info/extra'])assert(!pattern.test('/'+path));
for(const path of ['health','api/v1/auth/launcher/ticket','api/v1/auth/launcher/exchange','api/v1/saves/me','api/v1/worlds/','api/v1/worlds/map','api/v1/worlds/regions','api/v1/trades/'+version.id+'/cancel'])assert(pattern.test('/'+path));
console.log('PASS player path allowlist');
