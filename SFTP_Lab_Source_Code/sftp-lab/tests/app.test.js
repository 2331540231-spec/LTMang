// Controller tests with a minimal DOM double; not browser E2E tests.
import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
class Element {
 constructor(){this.children=[];this.hidden=false;this.value='';this.disabled=false;this.textContent='';this.className='';this.classList={add(){},remove(){},toggle(){}};}
 append(...nodes){this.children.push(...nodes);}
 replaceChildren(...nodes){this.children=nodes;}
 get firstChild(){return this.children[0];}
 get lastChild(){return this.children.at(-1);}
}
const html=await readFile(new URL('../dist/index.html',import.meta.url),'utf8');
for(const scenario of ['success','host','auth','tamper','network','cancel']){
 test(`controller: ${scenario}`,async()=>{
  const elements=new Map([...html.matchAll(/id="([^"]+)"/g)].map(m=>[m[1],new Element()]));
  function find(id){if(elements.has(id))return elements.get(id);for(const e of elements.values())for(const c of e.children)if(c.id===id)return c;throw new Error(`Missing DOM element ${id}`);}
  globalThis.document={getElementById:find,createElement:()=>new Element(),querySelectorAll:()=>[],body:new Element()};
  const realTimeout=globalThis.setTimeout;
  globalThis.setTimeout=(callback)=>realTimeout(callback,1);
  try{
   await import(`../dist/app.js?case=${scenario}`);
   find('scenario').value=scenario==='cancel'?'success':scenario;
   const run=find('start').onclick();
   if(scenario==='cancel')find('cancel').onclick();
   await run;
   assert.equal(find('start').disabled,false);
   assert.equal(find('scenario').disabled,false);
   assert.equal(find('cancel').hidden,true);
   assert.equal(find('result').hidden,scenario!=='success');
   if(scenario==='success'){
    assert.equal(find('progress').value,100);
    assert.equal(find('sourceHash').textContent,find('targetHash').textContent);
    assert.equal(find('sourceHash').textContent.length,64);
   }else{
    assert.equal(find('runTag').textContent,scenario==='cancel'?'ĐÃ HỦY':'ĐÃ CHẶN');
    const errorStep={host:0,auth:2,tamper:4,network:3,cancel:0}[scenario];
    assert.equal(find(`step${errorStep}`).className,'step error');
   }
  }finally{globalThis.setTimeout=realTimeout;delete globalThis.document;}
 });
}
