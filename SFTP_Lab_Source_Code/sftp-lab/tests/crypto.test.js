import test from 'node:test';
import assert from 'node:assert/strict';
import {sessionKeys,seal,open,sha256} from '../dist/crypto.js';
test('ECDH agrees; binary, Unicode and empty payloads round-trip',async()=>{for(const data of [new Uint8Array(),new TextEncoder().encode('Truyền tệp an toàn 🔒'),crypto.getRandomValues(new Uint8Array(65536))]){const k=await sessionKeys();const p=await seal(data,k.send);assert.equal(p.iv.length,12);assert.equal(p.ciphertext.length,data.length+16);assert.deepEqual(await open(p,k.receive),data);assert.equal(await sha256(await open(p,k.receive)),await sha256(data));}});
test('tampering ciphertext, IV or authentication tag is rejected',async()=>{const k=await sessionKeys();for(const part of ['ciphertext','iv','tag']){const p=await seal(new Uint8Array([1,2,3]),k.send);if(part==='iv')p.iv[0]^=1;else p.ciphertext[part==='tag'?p.ciphertext.length-1:0]^=1;await assert.rejects(open(p,k.receive));}});
test('different session key cannot decrypt',async()=>{const a=await sessionKeys(),b=await sessionKeys();await assert.rejects(open(await seal(new Uint8Array([42]),a.send),b.receive));});
test('SHA-256 known vector',async()=>assert.equal(await sha256(new TextEncoder().encode('abc')),'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad'));
