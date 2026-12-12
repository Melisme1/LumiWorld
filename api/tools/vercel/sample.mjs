const history=["admin.config.restore","admin.notice.draft","admin.config.update","admin.enter"].map((action,i)=>({
  username:i%2?"Mây":"Trúc",action,success:true,at:new Date(Date.now()-60000*(i+1)*18).toISOString()
}));
async function stats(key,dates){
  const n=Math.round((Date.parse(dates.to)-Date.parse(dates.from))/86400000)+1;
  const days=Array.from({length:n},(_,i)=>({day:shift(dates.from,i),players:{active:42+((i*13+5)%33),new:3+(i*7)%9},
    market:{sold:12+i%6,coinsTraded:850+i*14},world:{shares:9+i%3,visits:75+i%11},ads:{claimed:8+i%2}}));
  return {daily:{days},history:{items:history},accounts:{total:1200,locked:2,active:days.at(-1).players.active,yesterday:days.at(-2).players.active,
    new:days.reduce((s,x)=>s+x.players.new,0),previous:n*6},payments:{paid:3,amount:0,sandbox:180000,unknown:0},
    queue:{missing:0,overdue:1,openCases:2}}[key];
}
const api=stats;
async function block(el,load,draw){draw(await load())}
export {$,icon,esc,num,today,day,url,table,pill,empty,api,block,stats,shortDate,avatar,shift,history};
