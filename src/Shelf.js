(action,index) => {
 const all=(selector,root=document)=>[...root.querySelectorAll(selector)];
 const txt=(n,s)=>n.querySelector(s)?.textContent?.trim()||'';
 if(location.origin==='https://t.bilibili.com'){
   if(action==='more'){
     document.querySelector('.bili-dyn-list-loading')?.scrollIntoView({block:'center'});
     window.scrollTo(0,document.documentElement.scrollHeight);return true;
   }
   const Items=[];
   window.__tvAlbumPending=false;
   const album=/*album*/;
   for (const node of all('.bili-dyn-item')){
     const author=txt(node,'.bili-dyn-title__text'), body=node.querySelector('.bili-dyn-item__body');
     if(!author||!body)continue;
     const video=body.querySelector('a[href*="/video/BV"],a[href*="/video/av"]');
     const desc=body.innerText?.trim()||body.textContent?.trim()||'';
     const title=txt(body,'.bili-dyn-card-video__title,.bili-dyn-card-article__title,.bili-dyn-content__orig__desc,.bili-rich-text')||desc.split('\n')[0]||'图片动态';
     Items.push({Pictures:album(body),Title:title.slice(0,300),Author:author,Time:txt(node,'.bili-dyn-time'),Url:video?.href||'',Body:desc.slice(0,8000)});
   }
   if(window.__tvAlbumPending)return null;
   return {Items,Next:true,Login:!!document.querySelector('.mini-style-body'),Empty:!!document.querySelector('.bili-dyn-list-empty')?.offsetHeight};
 }
 if(location.origin!=='https://space.bilibili.com'||!location.pathname.includes('/favlist'))return null;
 const folders=all('.fav-sidebar-item');
 if(action==='folder'){
    const sel=folders[index]?.querySelector('.vui_sidebar-item');
    if(!sel)return false;
    sel.click();return true;
 }
 const pager=all('.fav-list-main .vui_pagenation--btn-side');
 const available=b=>!!b&&!b.disabled&&!b.classList.contains('vui_button--disabled');
 if(action==='next'||action==='prev'){
    const b=action==='next'?pager.at(-1):pager[0];
    if(!available(b))return false;b.click();return true;
 }
 const Folders=folders.map((el,i)=>({Name:txt(el,'.vui_sidebar-item-title .vui_ellipsis')||el.title||('目录 '+(i+1)),Count:txt(el,'.vui_sidebar-item-right'),Index:i,Selected:!!el.querySelector('.vui_sidebar-item--active')}));
 const Items=[];
 for(const card of all('.fav-list-main .bili-video-card')){
   const a=card.querySelector('a[href*="/video/BV"],a[href*="/video/av"]');
   const title=txt(card,'.bili-video-card__title')||a?.title;
   if(title)Items.push({Title:title,Author:txt(card,'.bili-video-card__author'),Time:txt(card,'.bili-cover-card__stats__duration,.bili-cover-card__stat,.bili-video-card__text'),Url:a?.href||'',Body:''});
 }
 return {Items,Folders,Next:available(pager.at(-1)),Prev:available(pager[0]),Page:Number(txt(document,'.fav-list-main .vui_button--active'))||1,Empty:!!document.querySelector('.fav-list-main [class*="empty"],.fav-list-main [class*="no-data"]')};
}
