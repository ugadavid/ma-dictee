'use strict';
if (window === top && location.origin === 'https://chatgpt.com') {
  const composer = messageEditor();
  chrome.runtime.onMessage.addListener((message, sender, reply) => {
    if (sender.id !== chrome.runtime.id || sender.tab) return;
    composer(message).then(reply, () => reply({state:'unknown'}));
    return true;
  });
}
