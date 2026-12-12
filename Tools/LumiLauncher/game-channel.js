// Only the signed game metadata passes through Vercel. The installer link stays static.
import { formatSize } from "./site-info.js";
const keyBase64 = "__PUBLIC_KEY__";
const bytes = text => Uint8Array.from(atob(text), c => c.charCodeAt(0));
const find = id => document.getElementById(id);
async function refresh() {
  const response = await fetch("/channels/stable.json", {cache:"no-store"});
  if (response.status === 404) return;
  if (!response.ok) throw Error("Unavailable");
  const {payload, signature} = await response.json();
  const data = bytes(payload);
  const key = await crypto.subtle.importKey("spki", bytes(keyBase64), {name:"ECDSA",namedCurve:"P-256"}, false, ["verify"]);
  if (!await crypto.subtle.verify({name:"ECDSA",hash:"SHA-256"}, key, bytes(signature), data))
    throw Error("Invalid signature");
  const game = JSON.parse(new TextDecoder().decode(data));
  if (game.preview !== false || game.installer || !/^\d+\.\d+\.\d+$/.test(game.version) ||
      !/^[a-f0-9]{64}$/.test(game.manifestHash) || ![game.downloadBytes,game.requiredBytes,game.installBytes].every(n=>Number.isSafeInteger(n) && n>0))
    throw Error("Invalid game");
  const description = find("dlStatus") || find("homeDesc");
  description.textContent = "Game " + game.version + " đã phát hành. Mở launcher để tải " +
    formatSize(game.downloadBytes) + " dữ liệu game, dung lượng sau cài đặt " + formatSize(game.installBytes) + ".";
  (find("diskSpace") || find("homeSpace")).textContent = formatSize(game.requiredBytes);
  if (find("dlChangelog") && game.notes) {
    const li = document.createElement("li");
    li.textContent = game.notes;
    find("dlChangelog").replaceChildren(li);
    find("changelogSection").hidden = false;
  }
}
refresh().catch(() => {
  (find("dlStatus") || find("homeDesc")).textContent =
    "Chưa kiểm tra được phiên bản game. Bạn vẫn có thể tải launcher và kiểm tra lại sau.";
});
