// Reuse the exact Velopack archive embedded in Setup. No second upload of the same bytes.
import {readFile,writeFile,mkdir} from "node:fs/promises";
import {createHash,verify} from "node:crypto";
const sha = data => createHash("sha256").update(data).digest("hex");
const config = JSON.parse(await readFile("distribution.json","utf8"));
const envelope = JSON.parse(await readFile("public/channels/launcher.json","utf8"));
const data = Buffer.from(envelope.payload,"base64");
if (!verify("sha256", data, {key:Buffer.from(config.publicKey,"base64"),type:"spki",format:"der",dsaEncoding:"ieee-p1363"},
            Buffer.from(envelope.signature,"base64"))) throw Error("Bad launcher signature");
const policy = JSON.parse(data);
if (policy.preview || policy.packageId !== "LumiWorld.Launcher" || !/^\d+\.\d+\.\d+$/.test(policy.version))
  throw Error("Not a public launcher");
const setup = await readFile("public/launcher/"+policy.version+"/LumiWorldSetup.exe");
const pkg = setup.subarray(setup.length-policy.size);
if (sha(pkg)!==policy.sha256) throw Error("Velopack package mismatch");
await mkdir("public/updates",{recursive:true});
await writeFile("public/updates/LumiWorld.Launcher-"+policy.version+"-full.nupkg",pkg);
console.log("Verified Vercel launcher update",policy.version,sha(pkg));
// Preserve immutable links already given to players, checking every previous installer by hash.
for (const [version,hash] of Object.entries(JSON.parse(await readFile("previous-setups.json","utf8")))) {
  if (!/^\d+\.\d+\.\d+$/.test(version) || version===policy.version) throw Error("Invalid previous version");
  const dir="launcher/"+version;
  const path=dir+"/LumiWorldSetup.exe";
  let old;
  try { old=await readFile("public/"+path); }
  catch(e) {
    if(e.code!=="ENOENT")throw e;
    const res=await fetch(new URL(path,config.origin),{redirect:"error"});
    if(!res.ok)throw Error("Previous installer HTTP "+res.status);
    old=Buffer.from(await res.arrayBuffer());
  }
  if(sha(old)!==hash)throw Error("Previous installer hash mismatch");
  await mkdir("public/"+dir,{recursive:true});
  await writeFile("public/"+path,old);
}
