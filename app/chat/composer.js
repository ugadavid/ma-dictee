'use strict';
// Aucune recherche dans la page. Seul l'éditeur qui a déjà le focus est éligible.
function messageEditor(){
  let pin,changed=Date.now();
  // Si la liaison démarre à froid, aucun report du geste sur un nouveau champ.
  const mark=()=>{changed=Date.now()};
  for(const name of ['focus','blur','visibilitychange','selectionchange','input','beforeinput','compositionstart','popstate','hashchange'])
    window.addEventListener(name,mark,true);
  for(const name of ['navigate','currententrychange'])
    window.navigation?.addEventListener(name,mark);
  function active(){
    const f=document.activeElement;
    if(document.hidden||!document.hasFocus()||!f||
       f.closest('article,dialog,[role=dialog],[role=search],[role=searchbox],[data-message-id],[data-message-author-role],[aria-disabled=true],[aria-readonly=true],[inert],[hidden]')||
       !f.checkVisibility({visibilityProperty:true,opacityProperty:true})||getComputedStyle(f).webkitTextSecurity!=='none')return null;
    const rich=f.isContentEditable&&f.matches('[contenteditable]')&&!f.parentElement?.isContentEditable;
    const plain=f instanceof HTMLTextAreaElement&&!f.disabled&&!f.readOnly;
    if(!rich&&!plain)return null;
    // Sur l'accueil connecté l'éditeur peut être hors formulaire. Seuls
    // les identifiants du composeur ou son nom accessible exact sont admis.
    const named=['aria-label','placeholder','aria-placeholder','data-placeholder'].some(k=>
      /^(Ask ChatGPT|Message ChatGPT|Demander à ChatGPT|Envoyer un message à ChatGPT)$/i.test(f.getAttribute(k)||''));
    const known=f.matches('#prompt-textarea.ProseMirror,textarea#mobile-composer-prompt[name=prompt]');
    const container=f.closest('form,#composer-background,[data-type="unified-composer"],[data-testid="composer"]');
    if(!known&&!named&&!(container&&f.id==='prompt-textarea'))return null;
    return f;
  }

  // Offsets UTF-16 dans les paragraphes de ProseMirror. Une ligne vide
  // terminée par un br de présentation compte pour zéro caractère.
  function read(field){
    if(active()!==field)return null;
    if(field instanceof HTMLTextAreaElement){
      if(field.value.length>65536)return null;
      return {text:field.value,a:field.selectionStart,b:field.selectionEnd,direction:field.selectionDirection};
    }
    const sel=getSelection();
    if(sel.rangeCount!==1)return null;
    const range=sel.getRangeAt(0);
    if(!field.contains(range.startContainer)||!field.contains(range.endContainer))return null;
    let text='',a=-1,b=-1;
    function put(node,offset,length){
      if(node===range.startContainer&&range.startOffset>=offset&&range.startOffset<=offset+length)
        a=text.length+range.startOffset-offset;
      if(node===range.endContainer&&range.endOffset>=offset&&range.endOffset<=offset+length)
        b=text.length+range.endOffset-offset;
    }
    function visit(node){
      if(node.nodeType===3){
        put(node,0,node.length);
        text+=node.data;
      }else if(node.nodeName==='BR'){
        if(!node.classList.contains('ProseMirror-trailingBreak')&&node.nextSibling)text+='\n';
      }else{
        if(node!==field&&(!/^(P|DIV|SPAN|B|I|STRONG|EM|U|CODE|S|A)$/.test(node.nodeName)||!node.isContentEditable))
          throw new Error();
        let i=0;
        for(const child of node.childNodes){
          if(i&&node===field&&/^(P|DIV)$/.test(child.nodeName))text+='\n';
          put(node,i++,0);
          visit(child);
          if(text.length>65536)throw new Error();
        }
        put(node,i,0);
      }
    }
    try{visit(field)}catch{return null}
    if(a<0||b<a)return null;
    return {text,a,b,start:range.startContainer,end:range.endContainer,direction:sel.direction};
  }
  function forget(){
    if(!pin)return;
    pin.events.abort();
    clearTimeout(pin.expiry);
    pin.observer.disconnect();
    pin=null;
  }
  // Aucun caractère du brouillon ne sort de ce contexte. Les exemples
  // transmis représentent les classes utilisées par insertionPlan.
  function edge(c,left){
    if(!c)return '';
    if(/\s/u.test(c))return ' ';
    if(left&&c==='«')return '«';
    if(left&&"([‘’'-".includes(c))return '(';
    if(!left&&".,)]’'".includes(c))return '.';
    if(!left&&';:!?»'.includes(c))return ';';
    return 'x';
  }
  async function fingerprint(text){
    const hash=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(text));
    return new Uint8Array(hash).join('.');
  }
  function hold(field,v,id){
    const {text,...before}=v;
    const events=new AbortController(), observer=new MutationObserver(forget);
    const expiry=setTimeout(forget,175000);
    pin={field,before,digest:fingerprint(text),events,observer,expiry,id,entry:window.navigation?.currentEntry};
    for(const name of ['blur','pagehide','visibilitychange','focusout','beforeinput','input',
      'compositionstart','selectionchange','popstate','hashchange'])
      window.addEventListener(name,forget,{capture:true,signal:events.signal});
    for(const name of ['navigate','currententrychange'])
      window.navigation?.addEventListener(name,forget,{signal:events.signal});
    observer.observe(field,{subtree:true,characterData:true,childList:true});
  }
  function same(p,now){
    if(!p||p!==pin||p.observer.takeRecords().length||p.entry!==window.navigation?.currentEntry)return false;
    return now&&Object.keys(p.before).every(k=>p.before[k]===now[k]);
  }
  return async function run(m){
    const p=pin;
    if(m.op==='forget'){if(p?.id===m.id)forget();return {state:'idle'}}
    if(m.op==='probe')return {state:active()?'ready':'click'};
    if(m.op==='check')return {state:p&&p.id===m.id&&same(p,read(p.field))?'ready':'lost'};
    if(!m.id||Date.now()>m.until)return {state:'lost'};
    if(m.op==='aim'){
      forget();
      if(!Number.isSafeInteger(m.since)||m.since<changed||Date.now()-m.since>3000)return {state:'lost'};
      const f=active(),v=f&&read(f);
      if(!v)return {state:'click'};
      hold(f,v,m.id);
      return {state:'armed',selected:v.a!==v.b,left:edge(v.text[v.a-1],true),right:edge(v.text[v.b])};
    }
    if(m.op!=='apply'||!p||p.id!==m.id)return {state:'lost'};
    const {field}=p,before=read(field);
    if(!same(p,before)||await fingerprint(before.text)!==await p.digest)return {state:'lost'};
    // Détecter aussi une affectation de value sans événement durant le calcul.
    const now=read(field);
    if(!same(p,now)||now.text!==before.text||Date.now()>m.until)return {state:'lost'};
    forget();
    const s=m.fragment;
    if(typeof s!=='string'||!s.length||s.length>4096||/[\0-\x09\x0b-\x1f]/.test(s))return {state:'refused'};
    const expected=before.text.slice(0,before.a)+s+before.text.slice(before.b);
    const at=before.a+s.length;
    if(expected===before.text)return {state:'refused'};
    // Édition de texte uniquement. Aucun événement clavier, HTML ou submit.
    if(!document.execCommand('insertText',false,s))return {state:'unknown'};
    function verdict(){
      const v=read(field);
      return !v?'unknown':v.text===expected&&v.a===at&&v.b===at?'verified':'mismatch';
    }
    await new Promise(resolve=>setTimeout(resolve,110));
    const first=verdict();
    await new Promise(resolve=>setTimeout(resolve,240));
    return {state:first==='verified'?verdict():first};
  };
}
