(action,index) => {
 if(location.origin!=='https://www.bilibili.com'||!location.pathname.startsWith('/video/'))return null;
 const host=document.querySelector('bili-comments'), c=host?.shadowRoot;
 if(!c)return null;
 const pick=(el,s)=>el?.shadowRoot?.querySelector(s);
 const header=c.querySelector('bili-comments-header-renderer');
 const all=[...c.querySelectorAll('bili-comment-thread-renderer')];
 if(action==='start'||action==='more'){
   const n=action==='start'?host:all.at(-1)||host;
   n.scrollIntoView({block:action==='start'?'start':'end'});
   window.dispatchEvent(new Event('scroll'));return true;
 }
 if(action==='best'||action==='new'){
   const sw=header?.shadowRoot?.querySelectorAll('#sort-actions bili-text-button')?.[action==='best'?0:1];
   if(!sw)return false;(pick(sw,'button')||sw).click();return true;
 }
 if(action==='expand'){
   const group=pick(all[index],'bili-comment-replies-renderer');
   const control=pick(group,'#view-more bili-text-button')||pick(group,'#view-more');
   if(!control)return false;
   (pick(control,'button')||control).click();return true;
 }
 const reset=()=>{
    document.querySelector('#tv-write')?.remove();
    host.style.removeProperty('visibility');
 };
 if(action==='close'){reset();return true;}
 if(action==='write'||action==='reply'){
   reset();
   if(action==='reply'){
     const button=pick(pick(pick(all[index],'bili-comment-renderer'),'bili-comment-action-buttons-renderer'),'#reply button');
     if(!button)return false;
     button.click();
   }
   const style=document.createElement('style');style.id='tv-write';
   style.textContent=`

     html body bili-comments{visibility:visible!important;position:fixed!important;z-index:2147483647!important;bottom:0!important;left:0!important;right:0!important;top:auto!important;background:white!important;color:#222!important;max-height:54vh!important;overflow:auto!important;width:100%!important;height:auto!important;box-sizing:border-box!important;padding:10px!important}
   `;
   host.style.setProperty('visibility','visible','important');
   document.head.append(style);
   const clean=[];
   function inject(shadow,css){if(!shadow)return;const n=document.createElement('style');n.textContent=css;shadow.append(n);clean.push(n);}
   inject(c, action==='write'?'#contents,#end,#reply-commentbox{display:none!important}':'#header,#end,#new{display:none!important} #contents{min-height:0!important} #feed> *:not([data-tv-target]){display:none!important}');
   if(action==='write'){
      inject(header?.shadowRoot,'#navbar{display:none!important}#commentbox{margin:0!important}');
   }else{
      const t=all[index];t.setAttribute('data-tv-target','');
      inject(t.shadowRoot,'#comment,#replies{display:none!important}');
   }
   const obs=new MutationObserver(()=>{
      if(style.isConnected)return;
      obs.disconnect();clean.forEach(n=>n.remove());all.forEach(n=>n.removeAttribute('data-tv-target'));
   });
   obs.observe(document.head,{childList:true});return true;
 }
 const val=(node,s)=>node?.shadowRoot?.querySelector(s)?.textContent?.trim()||'';
 function imageUrl(raw){
   if(typeof raw!=='string'||!raw)return '';
   try{
     const u=new URL(raw,location.href);
     if(!['http:','https:'].includes(u.protocol)||!/^i\d+\.hdslb\.com$/.test(u.hostname)||!u.pathname.startsWith('/bfs/'))return '';
     return 'https://'+u.hostname+u.pathname.split('@')[0];
   }catch{return '';}
 }
 function toComment(el,source){
   const data=el?.data||source||{}, actions=pick(el,'bili-comment-action-buttons-renderer');
   const content=data.content||source?.content||{};
   const pictures=new Set(), emotes=new Map();
   for(const pic of Array.isArray(content.pictures)?content.pictures:[]){
     const url=imageUrl(pic.img_src||pic.url);
     if(url)pictures.add(url);
   }
   if(!pictures.size){
     const container=pick(el,'bili-comment-pictures-renderer')?.shadowRoot;
     for(const node of container?.querySelectorAll('img,bili-image')||[]){
       const img=node.shadowRoot?.querySelector('img')||node;
       const url=imageUrl(img.currentSrc||img.src||img.dataset.src);
       if(url)pictures.add(url);
     }
   }
   const rich=pick(el,'bili-rich-text');
   const rendered=pick(rich,'#contents');
   const copy=content.message&&content.emote?null:rendered?.cloneNode(true);
   for(const img of copy?.querySelectorAll('img')||[]){
     const name=img.alt||img.title||'',url=imageUrl(img.src||img.dataset.src);
     if(name&&url)emotes.set(name,url);
     img.replaceWith(name);
   }
   for(const [name,emote] of Object.entries(content.emote||{})){
     const url=imageUrl(emote?.url);
     if(name&&url)emotes.set(name,url);
   }
   const message=(content.message||copy?.textContent||'').slice(0,6000);
   return {Name:val(pick(el,'bili-comment-user-info'),'#user-name')||data.member?.uname||'用户',
     Body:message||(!pictures.size?'[图片]':''),Pictures:[...pictures].slice(0,18),
     Emotes:Object.fromEntries([...emotes].filter(([name])=>message.includes(name)).slice(0,80)),
     Time:val(actions,'#pubdate'),Likes:val(actions,'#count')||String(data.like||0)};
 }
 const List=all.map((thread,i)=>{
   const msg=pick(thread,'bili-comment-renderer');
   const group=pick(thread,'bili-comment-replies-renderer');
   const data=thread.data||{};
   const kids=[...group?.shadowRoot?.querySelectorAll('bili-comment-reply-renderer')||[]].map((x,j)=>
     toComment(x,x.data?.rpid?data.replies?.find(r=>r.rpid===x.data.rpid):data.replies?.[j]));
   if(!kids.length&&data.replies)for(const child of data.replies)kids.push(toComment(null,child));
   return {Index:i,Top:toComment(msg,data),Children:kids,Total:Math.max(Number(data.rcount||0),kids.length),Pinned:!!pick(msg,'#top')};
 });
 return {List,Count:val(header,'#count'),End:!!c.querySelector('#end')?.textContent?.trim(),Limit:!!c.querySelector('#limit-mask-tip')?.offsetHeight};
}
