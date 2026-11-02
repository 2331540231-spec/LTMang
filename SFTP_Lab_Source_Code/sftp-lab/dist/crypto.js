export const MAX_BYTES = 10 * 1024 * 1024;
export async function sessionKeys() {
  const options = {name:'ECDH', namedCurve:'P-256'};
  const a = await crypto.subtle.generateKey(options, false, ['deriveKey']);
  const b = await crypto.subtle.generateKey(options, false, ['deriveKey']);
  const derive = (priv, pub) => crypto.subtle.deriveKey({name:'ECDH', public:pub}, priv, {name:'AES-GCM', length:256}, false, ['encrypt','decrypt']);
  return {send:await derive(a.privateKey,b.publicKey), receive:await derive(b.privateKey,a.publicKey)};
}
export async function seal(data, key) {
  const iv = crypto.getRandomValues(new Uint8Array(12));
  const ciphertext = new Uint8Array(await crypto.subtle.encrypt({name:'AES-GCM',iv,tagLength:128},key,data));
  return {iv,ciphertext};
}
export async function open(packet,key) {
  return new Uint8Array(await crypto.subtle.decrypt({name:'AES-GCM',iv:packet.iv,tagLength:128},key,packet.ciphertext));
}
export async function sha256(data) {
  return Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',data)),x=>x.toString(16).padStart(2,'0')).join('');
}
