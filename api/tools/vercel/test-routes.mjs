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
  if(s===sites.api){
    // World regions (W1): the live rule from before regions is upgraded once, nothing else is accepted.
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
  }  const changes=[];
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
const pattern=new RegExp(sites.api.pattern);
for(const path of ['admin','swagger','api/v1/admin/me','api/v1/auth/admin-transfer','topup/pay','api/v1/inbox/dev-item','api/v1/payments/anything','api/v1/worlds/../admin','api/v1/worlds/regions/extra','api/v1/site/info/extra'])assert(!pattern.test('/'+path));
for(const path of ['health','api/v1/auth/launcher/ticket','api/v1/auth/launcher/exchange','api/v1/saves/me','api/v1/worlds/','api/v1/worlds/map','api/v1/worlds/regions','api/v1/trades/'+version.id+'/cancel'])assert(pattern.test('/'+path));
console.log('PASS player path allowlist');
// A draft left by an interrupted run of this script is discarded, exactly that one; any other draft blocks.
{
  const {memoryDrafts}=await import('../../../database/scripts/routes.mjs');
  const mine='00000000-0000-0000-0000-0000000000aa',theirs='00000000-0000-0000-0000-0000000000bb';
  for(const s of Object.values(sites)){
    // Live is maintenance; the staged draft (if any) points to the quick tunnel.
    function world(stagedVersion,stagedDest=target+'/$1'){
      const w={staged:stagedVersion,calls:[]};
      w.vc=(_,command,path,...args)=>{
        w.calls.push([command,path,...args].join(' '));
        if(command==='routes'){
          const x=sample(s);
          if(w.staged){
            if(args.includes('--diff')){
              x.version={id:w.staged};x.routes[1].action='~';
              delete x.routes[1].route.status;x.routes[1].route.dest=stagedDest;
            }else x.routes[1].staged=true;
          }
          return x;
        }
        if(path.includes('/routes/versions')){
          const id=args[args.indexOf('-f')+1].slice(3),action=args[args.lastIndexOf('-f')+1].slice(7);
          if(action==='discard'&&id===w.staged)w.staged=null;
          return {version:{id}};
        }
        // PATCH creates a new staged draft.
        w.staged=mine;return {version:{id:mine}};
      };
      return w;
    }
    const discards=w=>w.calls.filter(c=>c.includes('action=discard')).length;
    // 1. Promote fails after the reviewed PATCH: the record stays, the next run (maintenance) discards it.
    let drafts=memoryDrafts(),w=world(null);
    const failing=(...a)=>{const r=w.vc(...a);if(a[1]==='api'&&a[2].includes('/routes/versions'))return {};return r};
    await assert.rejects(switchSite(s,target,'qa',failing,probe,undefined,drafts),/PUBLISH_FAILED/);
    assert.equal(w.staged,mine);assert.equal(drafts.get(s).version,mine);
    await switchSite(s,null,'qa',w.vc,probe,undefined,drafts);
    assert.equal(discards(w),1);assert.equal(w.staged,null);assert.equal(drafts.get(s),null);
    // 2. A draft nobody recorded (made by a person or another tool) is never discarded.
    drafts=memoryDrafts();w=world(theirs);
    await assert.rejects(switchSite(s,null,'qa',w.vc,probe,undefined,drafts),/STAGED_CHANGES/);
    assert.equal(discards(w),0);assert.equal(w.staged,theirs);
    // 3. A recorded draft that was replaced by another version is left alone.
    drafts=memoryDrafts();drafts.set(s,{version:mine,dest:target+'/$1',transform:null});w=world(theirs);
    await assert.rejects(switchSite(s,null,'qa',w.vc,probe,undefined,drafts),/STAGED_CHANGES/);
    assert.equal(discards(w),0);
    // 4. Same version id but other content than recorded: left alone.
    drafts=memoryDrafts();drafts.set(s,{version:mine,dest:target+'/$1',transform:null});
    w=world(mine,'https://other-test.trycloudflare.com/$1');
    await assert.rejects(switchSite(s,null,'qa',w.vc,probe,undefined,drafts),/STAGED_CHANGES/);
    assert.equal(discards(w),0);
    // 5. A draft that also touches the private rule is someone else's change: left alone.
    drafts=memoryDrafts();drafts.set(s,{version:mine,dest:target+'/$1',transform:null});w=world(mine);
    const touched=(...a)=>{const r=w.vc(...a);if(a[1]==='routes'&&a.includes('--diff'))r.routes[0].action='~';return r};
    await assert.rejects(switchSite(s,null,'qa',touched,probe,undefined,drafts),/STAGED_CHANGES/);
    assert.equal(discards(w),0);
    // 7. Same version and target, but the staged secret header is not the one this script wrote: left alone.
    {
      const sec='s'.repeat(40),other='t'.repeat(40),named=namedOrigin+'/$1';
      const withHeader=(value)=>(...a)=>{const r=w.vc(...a);
        if(a[1]==='routes'&&a.includes('--diff'))r.routes[1].route.transforms=[{type:'request.headers',op:'set',target:{key:'x-lumi-origin'},args:value}];
        return r};
      // Record made by a real run with the right secret, then the draft carries another value.
      drafts=memoryDrafts();w=world(null,named);
      await assert.rejects(switchSite(s,namedOrigin,'qa',(...a)=>{const r=w.vc(...a);if(a[1]==='routes'&&a.includes('--diff'))r.routes[1].route.transforms=[{type:'request.headers',op:'set',target:{key:'x-lumi-origin'},args:sec}];if(a[1]==='api'&&a[2].includes('/routes/versions'))return {};return r},probe,sec,drafts),/PUBLISH_FAILED/);
      const record=JSON.stringify(drafts.get(s));
      assert(!record.includes(sec)&&drafts.get(s).transform?.mac,'record keeps only a keyed hash of the header value');
      await assert.rejects(switchSite(s,null,'qa',withHeader(other),probe,undefined,drafts),/STAGED_CHANGES/);
      assert.equal(discards(w),0);
      // The same draft with the recorded value is discarded.
      await switchSite(s,null,'qa',withHeader(sec),probe,undefined,drafts);
      assert.equal(discards(w),1);assert.equal(drafts.get(s),null);
      // A record in the earlier format (no hash) is never trusted.
      drafts=memoryDrafts();drafts.set(s,{version:mine,dest:target+'/$1',secret:false});w=world(mine);
      await assert.rejects(switchSite(s,null,'qa',w.vc,probe,undefined,drafts),/STAGED_CHANGES/);
      assert.equal(discards(w),0);
      // An unusable list keeps the record.
      drafts=memoryDrafts();drafts.set(s,{version:mine,dest:target+'/$1',transform:null});
      await assert.rejects(switchSite(s,null,'qa',()=>({}),probe,undefined,drafts));
      assert.equal(drafts.get(s)?.version,mine);
      for(const broken of [()=>({routes:[]}),()=>{const x=sample(s);x.routes.pop();return x}]){
        await assert.rejects(switchSite(s,null,'qa',broken,probe,undefined,drafts));
        assert.equal(drafts.get(s)?.version,mine,'an invalid list keeps the record');
      }
      // A discard that did not take effect keeps the record, and the next run discards again.
      drafts=memoryDrafts();drafts.set(s,{version:mine,dest:target+'/$1',transform:null});w=world(mine);
      const ignored=(...a)=>{if(a[1]==='api'&&a[2].includes('/routes/versions')){w.calls.push('action=discard');return {}}return w.vc(...a)};
      await assert.rejects(switchSite(s,null,'qa',ignored,probe,undefined,drafts),/STAGED_CHANGES/);
      assert.equal(drafts.get(s)?.version,mine);
      await switchSite(s,null,'qa',w.vc,probe,undefined,drafts);
      assert.equal(w.staged,null);assert.equal(drafts.get(s),null);
    }
    // 6. A successful switch leaves no record behind; a stale record without any draft is dropped.
    drafts=memoryDrafts();w=world(null);
    await switchSite(s,target,'qa',(...a)=>{const r=w.vc(...a);if(a[1]==='api'&&a[2].includes('/routes/versions'))w.staged=null;return r},probe,undefined,drafts);
    assert.equal(drafts.get(s),null);
    drafts.set(s,{version:mine,dest:null,transform:null});
    await switchSite(s,null,'qa',world(null).vc,probe,undefined,drafts);
    assert.equal(drafts.get(s),null);
  }
  console.log('PASS own interrupted draft is discarded; drafts made by others never are');
}
