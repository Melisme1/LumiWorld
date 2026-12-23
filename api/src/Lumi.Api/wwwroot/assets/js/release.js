// Stable snapshot copied from the release store. No game API is required.
import { snapshot } from "./release-config.js?v=12";
const bytes = text => Uint8Array.from(atob(text), c => c.charCodeAt(0));
export async function releaseInfo() {
  if (!snapshot) return null;
  const {config, envelope} = snapshot;
  const root = new URL(config.origin);
  const local = location.origin === "http://127.0.0.1:18421" && root.origin === location.origin;
  if (config.preview ? !local : root.protocol !== "https:") throw Error("Wrong release channel");
  const algorithm = {name:"ECDSA", namedCurve:"P-256"};
  const key = await crypto.subtle.importKey("spki",bytes(config.publicKey),algorithm,false,["verify"]);
  const payload = bytes(envelope.payload);
  if (!await crypto.subtle.verify({name:"ECDSA",hash:"SHA-256"},key,bytes(envelope.signature),payload))
    throw Error("Invalid signature");
  const data = JSON.parse(new TextDecoder().decode(payload));
  if (data.preview !== config.preview || !/^\d+\.\d+\.\d+$/.test(data.version) ||
      data.installer !== "launcher/"+data.version+"/LumiWorldSetup.exe" || !/^[0-9a-f]{64}$/.test(data.installerHash))
    throw Error("Invalid release");
  return {...data,url:new URL(data.installer,root).href};
}
