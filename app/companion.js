'use strict';
// Cette page ignore le document, les alias et toutes les commandes métier.
const [key,marker]=location.hash.slice(1).split(':');
if(/^[a-f0-9]{16}$/.test(marker))document.title='Alpes · '+marker;
history.replaceState(null,'','/');
const channel=new WebSocket('ws://'+location.host+'/speech',key);
const message=document.querySelector('p'), button=document.querySelector('button');
const Recognizer=window.SpeechRecognition||window.webkitSpeechRecognition;
let active=null,granting=false,lastPing=Date.now(),permissionStatus;
function send(data){
  if(channel.readyState===WebSocket.OPEN)channel.send(JSON.stringify(data));
}
function status(code,label){
  message.textContent=label;
  button.hidden=!['permission','denied','absent','site'].includes(code);
  send([code]);
}
function available(){
  status('ready','Prêt · Micro coupé');
}
async function inspect(){
  if(!Recognizer)return status('missing','Web Speech indisponible.');
  try{
    const p=permissionStatus=await navigator.permissions.query({name:'microphone'});
    p.onchange=()=>{
      if(!active&&!granting&&channel.readyState===WebSocket.OPEN)showPermission(p.state);
    };
    showPermission(p.state);
  }catch{status('permission','Clique pour autoriser le microphone.')}
}
function showPermission(state){
    if(state==='granted')available();
    else if(state==='denied')status('site','Micro bloqué. Vérifie le site dans Chrome, puis les accès Windows.');
    else status('permission','Autorise ce profil Chrome. Tu pourras ensuite dicter dans Ma Dictée.');
}
button.onclick=async e=>{
  if(!e.isTrusted||active||granting)return;
  granting=true;
  button.disabled=true;
  status('grant','Autorisation en cours…');
  try{
    const stream=await navigator.mediaDevices.getUserMedia({audio:true});
    stream.getTracks().forEach(t=>t.stop());
    available();
  }catch(error){
    if(error.name==='NotFoundError')status('absent','Micro absent. Vérifie la connexion.');
    else status('denied','Accès impossible. Vérifie le site dans Chrome et les autorisations Windows.');
  }
  finally{granting=false;button.disabled=false}
};
function emit(t,kind,detail=null){
  if(active===t)send([t.id,++t.seq,kind,detail]);
}
function release(t){
  if(!t.track)return;
  clearInterval(t.timer);
  if(t.context){t.context.close().catch(()=>{});t.context=null}
  t.track.stop();
  if(t.track.readyState==='ended'&&!t.released){
    t.released=true;
    emit(t,'released');
  }
}
function meter(t,stream){
  try{
    const audio=t.context=new AudioContext(), node=audio.createAnalyser();
    audio.createMediaStreamSource(stream).connect(node);
    const samples=new Float32Array(node.fftSize);
    t.timer=setInterval(()=>{
      if(audio.state!=='running')return;
      node.getFloatTimeDomainData(samples);
      const rms=Math.sqrt(samples.reduce((sum,v)=>sum+v*v,0)/samples.length);
      samples.fill(0);
      emit(t,'level',Math.min(100,Math.round(700*rms)));
    },250);
  }catch{} // Le niveau reste facultatif, sans nouvelle demande de capture.
}
function done(t){
  if(active!==t)return;
  release(t);
  if(!t.track)emit(t,'released');
  emit(t,'end',t.error||(t.stopping?'ok':'interrupted'));
  active=null;
  if(t.error==='site'||t.error==='not-allowed'){
    if(permissionStatus?.state==='granted')status('denied','Vérifie les accès Windows et Chrome. La cause reste incertaine.');
    else showPermission(permissionStatus?.state);
  }
  else if(t.error==='absent')status('absent','Aucun micro détecté. Vérifie la connexion.');
  else if(t.error==='audio-capture')status('denied','Micro indisponible. Vérifie sa connexion et les accès Windows.');
  else if(t.error==='service-not-allowed')status('service','Service vocal indisponible. Réessaie dans Ma Dictée.');
  else message.textContent='Micro coupé · Ma Dictée';
}
function stop(t,cancel){
  t.stopping=true;
  if(cancel)t.error='aborted';
  try{if(t.started)cancel?t.r.abort():t.r.stop()}
  catch{t.error='stopped'}
  release(t);
}
async function start(id,spoken){
  const t=active={id,seq:0};
  try{
    const r=t.r=new Recognizer();
    r.lang='fr-FR';
    r.continuous=true;
    r.interimResults=true;
    if('unspokenPunctuation' in r)r.unspokenPunctuation=!spoken;
    r.onstart=()=>emit(t,'started');
    r.onaudiostart=()=>emit(t,'audio');
    r.onresult=e=>{
      // Un instantané entier remplace le précédent, même si sa taille diminue.
      const segments=Array.from(e.results,s=>[s.isFinal,s[0].transcript]);
      if(segments.length>128||JSON.stringify(segments).length>12000){stop(t,true);return}
      emit(t,'parts',segments);
    };
    r.onerror=e=>{t.error=e.error;release(t)};
    r.onend=()=>done(t);
    const permission=await navigator.permissions.query({name:'microphone'});
    if(permission.state!=='granted'){t.error=permission.state==='denied'?'site':'not-allowed';done(t);return}
    if(t.stopping){t.error='aborted';done(t);return}
    const stream=await navigator.mediaDevices.getUserMedia({audio:{autoGainControl:false,noiseSuppression:false,echoCancellation:false}});
    t.track=stream.getAudioTracks()[0];
    if(!t.track||t.stopping||channel.readyState!==WebSocket.OPEN){t.error='aborted';done(t);return}
    t.track.onended=()=>{if(!t.stopping){stop(t,true);t.error='audio-capture'}};
    emit(t,'granted');
    message.textContent='Micro ouvert depuis Ma Dictée.';
    r.start(t.track);
    t.started=true;
    meter(t,stream);
  }catch(e){
    t.error=e.name==='NotAllowedError'?'not-allowed':e.name==='NotFoundError'?'absent':'audio-capture';
    done(t);
  }
}
function leave(){
  if(active)stop(active,true);
  if(permissionStatus)permissionStatus.onchange=null;
  channel.close();
  button.hidden=true;
  message.textContent='Liaison terminée. Tu peux fermer cette fenêtre.';
}
channel.onopen=inspect;
channel.onmessage=e=>{
  lastPing=Date.now();
  const [cmd,id,spoken]=JSON.parse(e.data);
  if(cmd==='ping')return;
  if(cmd==='bye'){leave();window.close();return}
  if(cmd==='start'&&!active&&!granting)start(id,spoken);
  if((cmd==='cancel'||cmd==='stop')&&active?.id===id)stop(active,cmd==='cancel');
};
channel.onclose=leave;
window.addEventListener('pagehide',leave);
setInterval(()=>{if(active&&Date.now()-lastPing>12000)leave()},2000);
