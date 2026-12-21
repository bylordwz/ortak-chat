// WebView2 calls this from the Windows Send button only. No credential access.
(message,phase,expectedUrl)=>{
 if(location.origin!=='https://app.lumni.live'||location.href!==expectedUrl||window.top!==window||
    /\/(?:dm|messages|mesajlar|inbox|private)(?:[/?#]|$)/i.test(location.pathname))return 'room';
 const visible=node=>node.getClientRects().length>0&&getComputedStyle(node).visibility==='visible';
 const excluded='dialog,[data-private],[data-dm],[data-testid="dm-input"],[data-testid="ozel-grup-girdi"]';
 if([...document.querySelectorAll('[role=dialog][aria-modal=true],dialog[open]')].some(visible))return 'dialog';
 // The public room uses "Kanala yaz". Generic "Mesaj yaz" can be a private thread.
 const fields=[...document.querySelectorAll('[data-yazi-kutusu] textarea,[data-yazi-kutusu] input:not([type]),[data-yazi-kutusu] input[type=text]')]
  .filter(n=>visible(n)&&!n.closest(excluded)&&[n.getAttribute('aria-label'),n.placeholder].some(s=>/^kanala yaz(?:…|\.*)$/i.test((s||'').trim())));
 if(!fields.length)return 'field';
 if(fields.length!==1)return 'ambiguous';
 const input=fields[0];
 if(input.disabled||input.readOnly)return 'disabled';
 if(phase==='fill'){
  if(input.value.length)return 'draft';
  if(input.maxLength>0&&message.length>input.maxLength)return 'length';
  const proto=input instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;
  Object.getOwnPropertyDescriptor(proto,'value').set.call(input,message);
  input.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:message}));
  return 'ready';
 }
 if(phase!=='send')return 'blocked';
 if(input.value!==message)return 'changed';
 // Lumni replaces the microphone with chat-send after React processes the text.
 const scope=input.closest('[data-livebar],[data-yatay-panel-kutu],[data-chatbox]')||input.closest('[data-yazi-kutusu]');
 const buttons=[...scope.querySelectorAll('button[data-testid="chat-send"]')].filter(n=>visible(n)&&!n.closest(excluded));
 if(buttons.length>1)return 'ambiguous';
 const button=buttons[0];
 if(!button||button.disabled||button.getAttribute('aria-disabled')==='true')return 'waiting';
 button.click();
 return 'clicked';
}
