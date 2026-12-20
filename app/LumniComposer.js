// Runs only after the local user presses "Gönder" in the Windows panel.
// Only an unambiguous public room composer may be used. Never read session data.
(message,phase,expectedUrl)=>{
 if(location.origin!=='https://app.lumni.live'||location.href!==expectedUrl||
    /\/(?:dm|messages|mesajlar|inbox|private)(?:[/?#]|$)/i.test(location.pathname))return 'room';
 const visible=n=>n.getClientRects().length>0&&getComputedStyle(n).visibility==='visible';
 const label=n=>[n.placeholder,n.title,n.getAttribute('aria-label'),n.getAttribute('data-placeholder')].filter(Boolean).join(' ').toLocaleLowerCase('tr');
 if(document.querySelectorAll('[role=dialog][aria-modal=true],dialog[open]').length)return 'field';
 const inputs=Array.from(document.querySelectorAll('textarea,input[type=text],input:not([type]),[contenteditable=true]')).filter(n=>
  visible(n)&&!n.disabled&&!n.readOnly&&!n.closest('[role=dialog],dialog,[data-private], [data-dm]')&&
  /sohbet|yorum|chat|yayına|mesaj yaz|mesajını yaz/.test(label(n))&&!/özel|direkt|private|direct|ara\b/.test(label(n)));
 if(inputs.length!==1)return 'field';
 const input=inputs[0];
 const value=()=>input.isContentEditable?input.innerText:input.value;
 let root=input.parentElement,button;
 for(let i=0;i<4&&root&&root!==document.body;i++,root=root.parentElement){
  if(root.querySelectorAll('textarea,input:not([type=hidden]),[contenteditable=true]').length>1)break;
  const buttons=Array.from(root.querySelectorAll('button')).filter(n=>visible(n)&&
    (/^(gönder|mesaj gönder|yorumu gönder|send|send message)$/i.test((label(n)||n.innerText).trim())||
     (n.type==='submit'&&n.form&&n.form===input.form&&n.form.querySelectorAll('button').length===1)||
     n.querySelector('svg.lucide-send,svg.lucide-send-horizontal')));
  if(buttons.length>1)return 'field';
  if(buttons.length){button=buttons[0];break;}
 }
 if(!button)return 'field';
 if(phase==='fill'){
  if(value().trim())return 'draft';
  if(input.maxLength>0&&message.length>input.maxLength)return 'length';
  if(input.isContentEditable)input.textContent=message;
  else Object.getOwnPropertyDescriptor(input instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype,'value').set.call(input,message);
  input.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:message}));
  return 'ready';
 }
 if(phase!=='send'||value()!==message||button.disabled||button.getAttribute('aria-disabled')==='true')return 'blocked';
 button.click();
 return 'clicked';
}
