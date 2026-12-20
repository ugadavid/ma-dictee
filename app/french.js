// Une seule analyse de la prise complète, avant tout développement des alias.
function voiceOrder(raw){
  const words=raw.normalize('NFC').toLocaleLowerCase('fr').replace(/[\p{P}\s]+/gu,' ').trim();
  const match=/^stop (?:efface|effaces|et face|et faces) (?:(?:le dernier|la dernière|le|la) )?(mot|ligne|phrase)$/.exec(words);
  return match?.[1]??(/^stop (annule|reprise)$/.exec(words)?.[1]||null);
}

function voiceRange(text,caret,unit){
  if(unit==='ligne'){
    const start=text.slice(0,caret).lastIndexOf('\n')+1;
    const end=text.indexOf('\n',caret);
    return end<0?[Math.max(0,start-1),text.length]:[start,end+1];
  }
  if(unit==='phrase'){
    const parts=[...new Intl.Segmenter('fr',{granularity:'sentence'}).segment(text)];
    const part=parts.find(s=>caret<s.index+s.segment.length)??parts.at(-1);
    if(!part)return [caret,caret];
    const end=part.index+part.segment.trimEnd().length;
    return [part.index,end+text.slice(end).match(/^[ \t]*/)[0].length];
  }
  return lastUnit(text,caret);
}

// Lire la ligne des deux côtés pour refuser une coupure au milieu d'une unité.
function lastUnit(text,caret){
  const first=text.lastIndexOf('\n',caret-1)+1;
  const next=text.indexOf('\n',caret);
  const line=text.slice(first,next<0?text.length:next);
  const at=caret-first;
  // Motifs fermés, sans espace autour du point de version, ni après
  // les deux points de l'heure. Une fin de phrase reste une frontière.
  const units=new RegExp([
    /<3|❤️?/,
    /\d{1,2}([./-])\d{1,2}\1(?:\d{4}|\d{2})(?![\p{L}\d]|\.\d)/,
    /\d{1,5}(?:\.\d{1,5}){2,3}(?![\p{L}\d]|\.\d)/,
    /(?:[01]?\d|2[0-3])(?::[0-5]\d(?::[0-5]\d)?|[ \u00a0\u202f]*h(?:[ \u00a0\u202f]*[0-5]?\d)?)(?![\p{L}\d]|:\d)/,
    /[+-]?(?:\d{1,3}(?:[ \u00a0\u202f]\d{3})+|\d+)(?:€\d{2}|(?:[,.]\d+)?(?:[ \u00a0\u202f]*(?:€|%|euros?\b))?)(?![\p{L}\d])/,
    /[\p{L}\p{N}][\p{L}\p{M}\p{N}]*(?:[’'‑-][\p{L}\p{M}\p{N}]+)*/
  ].map(pattern=>pattern.source).join('|'),'giu');
  let last;
  for(const token of line.matchAll(units)){
    if(token.index>=at)break;
    if(token.index+token[0].length>at)return [caret,caret];
    last=token;
  }
  if(!last)return [caret,caret];
  const tail=line.slice(last.index+last[0].length,at);
  if(!/^[\s.,!?;:…»”"')\]]*$/u.test(tail))return [caret,caret];
  let start=last.index, end=at;
  const right=line.slice(at);
  if(!right.trim()||/^[\s.,!?;:…]/u.test(right)){
    while(start>0&&/\s/u.test(line[start-1]))start--;
    if(!right.trim())end=line.length;
  }
  if(start===0&&right.trim()&&/^\s/.test(right))end+=right.match(/^\s+/u)[0].length;
  return [first+start,first+end];
}

function frenchWords(raw,aliases,spoken){
  const norm=s=>s.trim().replace(/\s+/g,' ').toLocaleLowerCase('fr');
  const pairs=aliases.filter(([k,v])=>k.trim()&&v.trim()).sort((a,b)=>b[0].length-a[0].length);
  const marks=new Map([["point d'interrogation",'?'],["point d'exclamation",'!'],
    ['point virgule',';'],['deux points',':'],['à la ligne','\n'],['virgule',','],['point','.']]);
  const keys=pairs.map(([k])=>k.trim().split(/\s+/).map(w=>w.replace(/[.*+?^$()|[\]{}\\]/g,'\\$&')).join('\\s+'));
  if(spoken)keys.push("point\\s+d['’ ](?:interrogation|exclamation)","point[- ]virgule","deux[- ]points","à la ligne","virgule","point");
  if(!keys.length)return raw;
  const pattern=new RegExp('(?<![\\p{L}\\p{M}\\p{N}_])(?:'+keys.join('|')+')(?![\\p{L}\\p{M}\\p{N}_])','giu');
  let result='',last=0,afterMark=false;
  for(const match of raw.matchAll(pattern)){
    let plain=raw.slice(last,match.index);
    if(afterMark)plain=plain.replace(/^[ \t]*[.,;:!?]+/,'');
    if(result.endsWith('\n'))plain=plain.trimStart();
    last=match.index+match[0].length;
    const key=norm(match[0]),pair=pairs.find(([k])=>norm(k)===key);
    afterMark=!pair;
    if(pair){
      result+=plain+pair[1];
      if(!match.index && /^[.?!…]*$/.test(raw.slice(last)))return pair[1];
    }else{
      const mark=marks.get(key.replace(/^point d[’ ]/,"point d'").replace('-',' '));
      result+=plain.replace(/[ \t]*[.,;:!?]*[ \t]*$/,'');
      if(/[;:!?]/.test(mark)&&result&&!/\s$/.test(result))result+='\u202f';
      result+=mark;
    }
  }
  const tail=raw.slice(last);
  return result+(afterMark?tail.replace(/^[ \t]*[.,;:!?]+/,''):tail);
}

function insertionPlan(text,start,end,phrase){
  if(/^[.,;:!?\n]/.test(phrase))while(start>0&&/[ \t]/.test(text[start-1]))start--;
  if(phrase.endsWith('\n'))while(/[ \t]/.test(text.charAt(end)))end++;
  const left=text.slice(0,start),right=text.slice(end);
  function space(a,b){
    if(!a||!b||/[\s(‘’'\[-]$/u.test(a)||/^[\s.,)\]’']/u.test(b))return '';
    return /^[;:!?»]/.test(b)||a.endsWith('«')?'\u202f':' ';
  }
  return {start,end,fragment:space(left,phrase)+phrase+space(phrase,right)};
}
