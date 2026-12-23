import assert from 'node:assert/strict';
import {sites,validate,switchSite,reconcile,tunnelOrigin,namedOrigin} from '../../../database/scripts/routes.mjs';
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
const secret='t'.repeat(40),secret2='u'.repeat(40);
const transform=v=>[{type:'request.headers',op:'set',target:{key:'x-lumi-origin'},args:v}];
function namedState(s,v=secret){
  const x=sample(s);
  delete x.routes[1].route.status;
  x.routes[1].route.dest=namedOrigin+'/$1';
  if(v!==null)x.routes[1].route.transforms=transform(v);
  return x;
}
for(const s of Object.values(sites)){
  assert.equal(validate(s,namedState(s)).dest,'https://origin.lumiworld.id.vn/$1');
  // The secret header goes only with the named host, in exactly one strict form.
  assert.throws(()=>validate(s,namedState(s,null)),/RULE_CHANGED/);
  for(const bad of [
    x=>x.transforms[0].op='append',x=>x.transforms[0].target.key='x-other',x=>x.transforms[0].args='short',
    x=>x.transforms.push(x.transforms[0]),x=>x.transforms[0].type='response.headers',x=>x.transforms[0].env=['ORIGIN'],
    x=>x.transforms[0].target.extra=1,x=>x.transforms=[]
  ]){const x=namedState(s);bad(x.routes[1].route);assert.throws(()=>validate(s,x),/RULE_CHANGED/)}
  const quick=sample(s);delete quick.routes[1].route.status;quick.routes[1].route.dest=target+'/$1';quick.routes[1].route.transforms=transform(secret);
  assert.throws(()=>validate(s,quick),/RULE_CHANGED/);
  const off=sample(s);off.routes[1].route.transforms=transform(secret);
  assert.throws(()=>validate(s,off),/RULE_CHANGED/);
  // Switching to the named host sends the secret transform and promotes only the reviewed diff.
  let patched=null,promoted=0;
  const fakeNamed=(cur,staged)=>(_,command,path,...args)=>{
    if(command==='routes')return args.includes('--diff')?Object.assign(staged(),{version}):cur();
    if(path.includes('/routes/versions'))promoted++;
    else patched=args.at(-1).body.route.route;
    return {version};
  };
  const stagedNamed=()=>{const x=namedState(s);x.routes[1].action='~';return x};
  await switchSite(s,namedOrigin,'qa',fakeNamed(()=>sample(s),stagedNamed),probe,secret);
  assert.deepEqual(patched.transforms,transform(secret));assert.equal(patched.dest,namedOrigin+'/$1');assert.equal(promoted,1);
  // Same host, new secret: the rule is updated too.
  patched=null;
  await switchSite(s,namedOrigin,'qa',fakeNamed(()=>namedState(s,secret2),stagedNamed),probe,secret);
  assert.deepEqual(patched.transforms,transform(secret));assert.equal(promoted,2);
  // Unchanged: nothing is written.
  patched=null;
  await switchSite(s,namedOrigin,'qa',fakeNamed(()=>namedState(s),stagedNamed),probe,secret);
  assert.equal(patched,null);assert.equal(promoted,2);
  // A staged diff with another secret is never promoted.
  await assert.rejects(switchSite(s,namedOrigin,'qa',fakeNamed(()=>sample(s),()=>{const x=namedState(s,secret2);x.routes[1].action='~';return x}),probe,secret),/UNEXPECTED_DIFF/);
  assert.equal(promoted,2);
  // No secret configured: refuse before touching Vercel.
  patched=null;
  await assert.rejects(switchSite(s,namedOrigin,'qa',fakeNamed(()=>sample(s),stagedNamed),probe,''),/MISSING_ORIGIN_SECRET/);
  assert.equal(patched,null);
  // Going offline drops the secret transform.
  patched=null;
  await switchSite(s,null,'qa',fakeNamed(()=>namedState(s),()=>{const x=sample(s);x.routes[1].action='~';return x}),probe,secret);
  assert.equal(patched.status,503);assert.equal(patched.transforms,undefined);
  for(const dest of ['https://api.lumiworld.id.vn/$1','https://origin.lumiworld.id.vn/x','https://origin.lumiworld.id.vn.evil.com/$1','https://origin.lumiworld.id.vn']){
    const x=sample(s);
    delete x.routes[1].route.status;
    x.routes[1].route.dest=dest;
    assert.throws(()=>validate(s,x),/BAD_TARGET/);
  }
  // The default probe rejects any other host before it contacts the network or Vercel.
  await assert.rejects(switchSite(s,'https://api.lumiworld.id.vn','0'.repeat(32),()=>sample(s)),/INVALID_TUNNEL/);
}
console.log('PASS named tunnel accepts exactly origin.lumiworld.id.vn, only with the secret header transform');
// This branch carries no world regions (W1): the live player rule stays unchanged.
assert(!sites.api.pattern.includes('regions'));
assert(!new RegExp(sites.api.pattern).test('/api/v1/worlds/regions'));
console.log('PASS no world regions route in this branch');
const pattern=new RegExp(sites.api.pattern);
for(const path of ['admin','swagger','api/v1/admin/me','api/v1/auth/admin-transfer','topup/pay','api/v1/inbox/dev-item','api/v1/payments/anything','api/v1/worlds/../admin','api/v1/site/info/extra'])assert(!pattern.test('/'+path));
for(const path of ['health','api/v1/auth/launcher/ticket','api/v1/auth/launcher/exchange','api/v1/saves/me','api/v1/worlds/','api/v1/worlds/map','api/v1/trades/'+version.id+'/cancel'])assert(pattern.test('/'+path));
console.log('PASS player path allowlist');
