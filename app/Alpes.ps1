# La référence reste la seule source des styles, SVG, fontes, licences et interactions.
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$html = (Get-Content -Raw -Encoding utf8 "$PSScriptRoot/../maquettes/Ma-Dictee-Alpes.html").Replace("`r`n","`n")
$hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($html)))
if ($hash -ne '316899039aaa22dc095b615f02bc2a68489cbc1be85cd68c3f086c36979a3606') {
    throw "La référence Alpes a changé ($hash). Vérifier les adaptations avant compilation."
}
function Replace-AlpsText([string]$From, [string]$To) {
    if (!$script:html.Contains($From)) { throw "Ancre absente : $From" }
    $script:html = $script:html.Replace($From, $To)
}
$start = $html.IndexOf('function redock(')
$end = $html.IndexOf("byId('detach').onclick=detach;", $start)
$html = $html.Remove($start, $end-$start).Insert($start, (Get-Content -Raw "$PSScriptRoot/floating.js") + "`n")
Replace-AlpsText '</style>' ((Get-Content -Raw "$PSScriptRoot/floating.css") + '</style>')
Replace-AlpsText "try{pip.resizeBy((next==='slim'?375:408)-pip.innerWidth,(next==='slim'?80:352)-pip.innerHeight);}`n      catch{flash('Redimensionne la fenêtre par le bord.');}" 'host(next);'
Replace-AlpsText 'let themeIndex=0;' 'let themeIndex=4;'
Replace-AlpsText 'Number(localStorage.getItem(themeKey))' 'Number(localStorage.getItem(themeKey)??4)'
Replace-AlpsText 'demande à Chrome une petite fenêtre au premier plan. Garde cet onglet ouvert. Si cette option est indisponible, le mini reste déplaçable dans la page.' 'garde le mini ou la capsule au-dessus des autres fenêtres, même si tu réduis le carnet. Utilise Rattacher, la croix du mini ou Alt + F4 sur le flottant pour revenir. Fermer la fenêtre principale quitte Ma Dictée.'
Replace-AlpsText 'ce navigateur' 'ce profil de Ma Dictée'
Replace-AlpsText 'le stockage local du navigateur pour cette adresse' 'le profil local de Ma Dictée'
Replace-AlpsText 'cet onglet' 'cette fenêtre'
Replace-AlpsText "dans l’onglet" "dans la fenêtre"
# WebView2 peut suspendre les minuteries de la fenêtre réduite.
Replace-AlpsText 'setInterval(()=>{' 'function updateClock(){'
Replace-AlpsText '},250);' '} setInterval(()=>{if(!pip)updateClock()},250);'
Replace-AlpsText 'clearTimeout(draftTimer)' 'draftTimer?.()'
Replace-AlpsText 'draftTimer=setTimeout(' 'draftTimer=visibleTimeout('
Replace-AlpsText 'clearTimeout(miniTimer)' 'miniTimer?.()'
Replace-AlpsText 'miniTimer=setTimeout(' 'miniTimer=visibleTimeout('
Replace-AlpsText 'function flash(text){' "function flash(text,warning=false){miniEl('miniToast').classList.toggle('takeWarning',warning);"
Replace-AlpsText "if(mEditor.selectionEnd===mEditor.value.length)mEditor.scrollTop=mEditor.scrollHeight;" "if(!voiceTake&&mEditor.selectionEnd===mEditor.value.length)mEditor.scrollTop=mEditor.scrollHeight;"
# Une sélection peut évoluer dans Studio sans modification du texte.
Replace-AlpsText "mEditor.onselect=mEditor.onblur=saveCaret;" "mEditor.onblur=saveCaret;"
Replace-AlpsText "miniEl('miniCount').textContent=n+(n>1?' mots':' mot');" "if(!miniEl('miniCount').dataset.bad)miniEl('miniCount').textContent=n+(n>1?' mots':' mot');"
# Studio et Mini exécutent la même commande. L'annulation garde aussi le
# défilement du Mini en mémoire, sans modifier les enregistrements locaux.
$start = $html.IndexOf("byId('erase').onclick=")
$end = $html.IndexOf("byId('copy').onclick=", $start)
$html = $html.Remove($start, $end-$start).Insert($start, "byId('erase').onclick=eraseText;`n")
Replace-AlpsText "miniEl('mErase').onclick=()=>{byId('erase').click();flash('Effacé · ↶ pour restaurer');};" "miniEl('mErase').onclick=eraseText;"
$start = $html.IndexOf('function beforeErase(){')
$end = $html.IndexOf('function leaveDraft()', $start)
$html = $html.Remove($start, $end-$start).Insert($start, (Get-Content -Raw "$PSScriptRoot/erase.js") + "`n")
Replace-AlpsText 'stop();writeText(undoPoint);undoPoint=null;' 'stop();const previous=undoPoint;writeText(previous);undoPoint=null;'
Replace-AlpsText "log('order','Modification annulée');changed();" "log('order','Modification annulée');changed();restoreEditContext(previous);"
# Protéger également un texte composé uniquement d'espaces lors de la
# commande explicite, et réessayer cette écriture en attente à la fermeture.
Replace-AlpsText 'if(!dirty||!editor.value.trim())return true;' 'if(!dirty||!editor.value||(!keepState&&!pendingDraft&&!editor.value.trim()))return true;'
# Garder le seuil et les phrases d'Alpes. Décider du résultat avant publication.
$start = $html.IndexOf('    const phrase=phrases[orderNumber++%phrases.length];')
$end = $html.IndexOf('  } else render();', $start)
if ($start -lt 0 -or $end -lt $start) { throw 'Fin de prise Alpes introuvable' }
$html = $html.Remove($start, $end-$start).Insert($start, "    return insertTake(phrases[orderNumber%phrases.length]);`n")
Replace-AlpsText "  } else render();`n}`nfunction updateClock(" "  }`n  render();return {result:'short'};`n}`nfunction updateClock("
Replace-AlpsText 'function beginTake(){' ((Get-Content -Raw "$PSScriptRoot/take.js") + "`nfunction beginTake(){")
Replace-AlpsText 'function changed(){' 'function changed(){documentEdited();'
Replace-AlpsText '  leaveDraft();' '  leaveDraft();documentEdited();'
Replace-AlpsText 'function reinsert(t){' 'function reinsert(t){if(writingTake||!retryRecovery())return;'
Replace-AlpsText 'format,miniScroll:mEditor.scrollTop};' 'format,direction:editor.selectionDirection,miniScroll:mEditor.scrollTop};'
Replace-AlpsText 'editor.setSelectionRange(data.start,data.end);' 'editor.setSelectionRange(data.start,data.end,data.direction);'
Replace-AlpsText 'mEditor.setSelectionRange(item.start,item.end);' 'mEditor.setSelectionRange(item.start,item.end,item.direction);'
Replace-AlpsText 'editor.setSelectionRange(mEditor.selectionStart,mEditor.selectionEnd);' 'editor.setSelectionRange(mEditor.selectionStart,mEditor.selectionEnd,mEditor.selectionDirection);'
Replace-AlpsText 'mEditor.setSelectionRange(editor.selectionStart,editor.selectionEnd);' 'mEditor.setSelectionRange(editor.selectionStart,editor.selectionEnd,editor.selectionDirection);'
Replace-AlpsText 'if(mEditor.value!==editor.value){' 'if(!takeRecovery && mEditor.value!==editor.value){'
Replace-AlpsText 'mEditor.readOnly=recording;' 'mEditor.readOnly=editor.readOnly=recording||!!takeRecovery;'
Replace-AlpsText 'function saveSession(copy){' 'function saveSession(copy){if(writingTake||!retryRecovery())return;'
Replace-AlpsText 'await navigator.clipboard.writeText(editor.value)' 'await navigator.clipboard.writeText(takeRecovery?.document.text??editor.value)'
foreach ($fn in 'eraseText','prepareClose','restore','beginTake','endTake') {
    Replace-AlpsText "function $fn(" "function core_$fn("
}
Replace-AlpsText "(format==='studio'?mic:mMic).focus" "if(!externalMode)(format==='studio'?mic:mMic).focus"
Replace-AlpsText "function setFormat(next)" "function core_setFormat(next,op)"
Replace-AlpsText "host(next);" "trace(op,'move','pending');host(['window',op?.id||'',next]);"
Replace-AlpsText "function flushDraft(keepState=false)" "function core_flushDraft(keepState,op)"
Replace-AlpsText "storeRow(draftPrefix,snapshot,10);" "storeRow(draftPrefix,snapshot,10);verifyRow(draftPrefix+snapshot.id,snapshot);trace(op,'read','verified');"
Replace-AlpsText "}catch{`n    pendingDraft=true;statusDraft(" "}catch(e){trace(op,'write',e?.name==='Mismatch'?'mismatch':'failed',e);`n    pendingDraft=true;statusDraft("
Replace-AlpsText "function saveSession(copy){" "function saveSession(copy){const op=request('save');"
Replace-AlpsText "if(!name){error.textContent=" "if(!name){trace(op,'finish','refused');error.textContent="
Replace-AlpsText "error.textContent='Session modifiée ailleurs" "trace(op,'finish','conflict');error.textContent='Session modifiée ailleurs"
Replace-AlpsText "localStorage.setItem(storagePrefix+id,JSON.stringify(record));" "trace(op,'write','pending');localStorage.setItem(storagePrefix+id,JSON.stringify(record));verifyRow(storagePrefix+id,record);"
Replace-AlpsText "}catch{error.textContent='Stockage local indisponible ou plein." "}catch(e){trace(op,'finish',e?.name==='Mismatch'?'mismatch':'failed',e);error.textContent='Stockage local indisponible ou plein."
Replace-AlpsText "current=record;dirty=false;finishDraft();" "current=record;dirty=false;finishDraft();trace(op,'finish','verified');"
Replace-AlpsText "catch{report('Historique indisponible." "catch(e){trace(simulation,'archive','failed',e);report('Historique indisponible."
Replace-AlpsText "storeRow(takePrefix,take,100);" "storeRow(takePrefix,take,100);verifyRow(takePrefix+take.id,take);if(realVoice())trace(simulation,'archive','verified');return true;"
Replace-AlpsText "await win.navigator.clipboard.writeText(source.value)" "await copyText(win,inside&&takeRecovery?takeRecovery.document.text:source.value)"
Replace-AlpsText "await navigator.clipboard.writeText(" "await copyText(window,"
Replace-AlpsText "function resumeDraft(item){" "function resumeDraft(item){const op=request('open');"
Replace-AlpsText "draftPrefix+item.id)||'null');}catch{}" "draftPrefix+item.id)||'null');}catch(e){trace(op,'load','failed',e);}"
Replace-AlpsText "if(!found||found.rev!==item.rev){" "if(!found||found.rev!==item.rev){trace(op,'finish','conflict');"
Replace-AlpsText "tell('Brouillon repris ·" "trace(op,'finish',editor.value===item.text?'restored':'mismatch');tell('Brouillon repris ·"
Replace-AlpsText '<script>' ("<script>`n'use strict';`n" + (Get-Content -Raw "$PSScriptRoot/trace.js") + "`n")
Replace-AlpsText '</style>' ((Get-Content -Raw "$PSScriptRoot/diagnostic.css") + '</style>')
Replace-AlpsText '<script>' ((Get-Content -Raw "$PSScriptRoot/diagnostic.html") + '<script>')
Replace-AlpsText "window.addEventListener('blur',endTake);" "window.addEventListener('blur',()=>{if(!pip)voiceBlur()});"
Replace-AlpsText "editor.value=sample.split('\n\n')[2];" "editor.value=realVoice()?'':sample.split('\n\n')[2];"
Replace-AlpsText "const short=Date.now()-takeStart<1000;" "const short=!realVoice()&&Date.now()-takeStart<1000;"
Replace-AlpsText 'function updateClock(){' 'function updateClock(){if(realVoice())return;'
Replace-AlpsText "byId('tryTake').hidden=!takes;" "byId('tryTake').hidden=realVoice()||!takes;"
Replace-AlpsText "miniEl(name).disabled=!editor.value||recording;" "miniEl(name).disabled=!editor.value||recording;paintVoice();"
Replace-AlpsText 'duration:Math.max(1,Math.round((Date.now()-takeStart)/1000))' 'duration:realVoice()?elapsed:Math.max(1,Math.round((Date.now()-takeStart)/1000))'
$pasteHelp="<p><b>Au curseur.</b> Détache la Capsule, clique dans un brouillon vide et dicte librement. À l’arrêt, Ma Dictée copie le texte puis demande un seul collage avec Ctrl+V. Le texte remplace le contenu du presse-papiers et y reste. Vérifie le résultat avant toute copie manuelle.</p>"
Replace-AlpsText "Bascule ou maintien du micro simulé." "Bascule ou maintien quand le micro a le focus."
Replace-AlpsText "<p>La maquette simule la dictée par une phrase d’exemple après une seconde de prise et le lecteur par un surlignage silencieux. Le bouton de réglage propose un texte long pour tester le défilement.</p>" $pasteHelp
Replace-AlpsText "Une prise d’au moins une seconde ajoute une phrase d’exemple." "Dicte en français avec Whisper ou Chrome."
Replace-AlpsText " Pour une autre application, utilise <b>Copier</b> puis Ctrl + V dans la destination.</p>" ("</p>"+$pasteHelp)
Replace-AlpsText "Le son reste simulé dans tous les formats." "La lecture reste simulée."
Replace-AlpsText "Les sessions et les alias de cette maquette" "Les sessions et les alias"
Replace-AlpsText '</style>' ((Get-Content -Raw "$PSScriptRoot/engine.css") + (Get-Content -Raw "$PSScriptRoot/destination.css") + '</style>')
Replace-AlpsText 'offerDraft();' ("offerDraft();`n" + (Get-Content -Raw "$PSScriptRoot/french.js") + "`n" + (Get-Content -Raw "$PSScriptRoot/preview.js") + "`n" + (Get-Content -Raw "$PSScriptRoot/destination.js") + "`n" + (Get-Content -Raw "$PSScriptRoot/engine.js") + "`n" + (Get-Content -Raw "$PSScriptRoot/voice.js") + "`n" + (Get-Content -Raw "$PSScriptRoot/diagnostic.js"))
Set-Content -LiteralPath $Destination -Value $html -Encoding utf8NoBOM -NoNewline
