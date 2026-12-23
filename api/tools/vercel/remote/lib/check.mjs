import gateway from "../api/bridge.mjs";
import {admin,web,webs,requireValid} from "./channel.mjs";
// Run during the production build. Never send a user session or print the deployment profile.
export async function gatewayCheck(){
 const req={method:"POST",headers:{host:new URL(admin).host,origin:admin,"sec-fetch-site":"same-origin","x-lumi-web":"1","content-type":"application/json"},body:{path:"/api/v1/admin/entry",method:"GET"}};
 let result;
 const res={setHeader(){},end(s){result=JSON.parse(s)}};
 await gateway(req,res);
 requireValid(res.statusCode===200&&result?.web===web&&JSON.stringify(result?.webs)===JSON.stringify(webs)&&result?.callback===admin+"/admin/"&&result.environment==="Máy chủ thật"&&result.passwordCheck===true);
}
