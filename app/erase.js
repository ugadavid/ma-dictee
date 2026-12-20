function eraseText() {
  const inMini = format !== 'studio';
  const notify = inMini ? flash : tell;
  if (recording || !editor.value) return false;

  // Ne pas arrêter le lecteur ni remplacer l'annulation tant que la version
  // courante n'est pas protégée. Une ancienne révision ne suffit pas.
  if (dirty) {
    if (!flushDraft(true)) {
      if (discarded) statusDraft('Secours supprimé ou modifié', true);
      notify(discarded
        ? 'Effacement annulé. Enregistre ton texte dans Studio.'
        : 'Effacement annulé. Copie ton texte ou réessaie.');
      return false;
    }
    activeDraft = null;
    lastErase = true;
  }

  // Un réessai immédiat peut précéder la disparition de l'alerte de Studio.
  if (byId('toast').textContent.startsWith('Effacement annulé')) byId('toast').hidden = true;
  if (inMini && !dirty) saveCaret();
  stop();
  remember();
  undoPoint.eraseContext = {
    direction: (inMini ? mEditor : editor).selectionDirection,
    miniScroll: mEditor.scrollTop
  };
  editor.value = '';
  log('order', 'Texte effacé · restauration disponible');
  changed();
  if (inMini) flash('Effacé · ↶ pour restaurer');
  return true;
}

function restoreEraseContext(previous) {
  if (!previous.eraseContext) return;
  const { direction, miniScroll } = previous.eraseContext;
  for (const field of [editor, mEditor])
    field.setSelectionRange(previous.start, previous.end, direction);
  editor.scrollTop = previous.scroll;
  mEditor.scrollTop = miniScroll;
}
