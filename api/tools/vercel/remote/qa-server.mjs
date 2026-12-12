import {handle} from "./api/bridge.mjs";
import {readFileSync} from "node:fs";
import http from "node:http";
const profile=JSON.parse(process.env.LUMI_ADMIN_LINK);
const root="D:/LumiDeploy/AdminRemote/portal";
const h=JSON.parse(readFileSync(root+"/vercel.json")).headers[0].headers;
http.createServer((req,res)=>{
  for(const {key,value} of h)res.setHeader(key,value);
  if(req.url==="/api/bridge")return handle(req,res,profile,true);
  const path=new URL(req.url,"http://localhost").pathname.replace(/\/$/,"/index.html");
  const mime={html:"text/html; charset=utf-8",css:"text/css",js:"text/javascript",woff2:"font/woff2",svg:"image/svg+xml"}[path.split(".").pop()];
  if(mime&&/^\/(admin|assets)\/[a-zA-Z0-9_\-\/]+\.[a-z0-9]+$/.test(path)){
    try{const data=readFileSync(root+"/public"+path);res.setHeader("Content-Type",mime);return res.end(data)}catch{}
  }
  res.statusCode=404;res.end()
}).listen(18131,"127.0.0.1");
