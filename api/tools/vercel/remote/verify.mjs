import {gatewayCheck} from "./lib/check.mjs";
if(process.env.VERCEL_ENV==="production"){
  await gatewayCheck();
  console.log("Verified private admin entry");
}else if(process.env.LUMI_ADMIN_LINK)throw Error("Unexpected preview environment");
