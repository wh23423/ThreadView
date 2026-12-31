(mode, key, action) => {
    const all=(s,node=document)=>[...node.querySelectorAll(s)];
    const text=(s,node=document)=>node.querySelector(s)?.textContent?.trim()||'';
    const profile=a=>a?.origin==='https://space.bilibili.com' && a.pathname.match(/^\/(\d{1,20})\/?$/)?.[1]||'';
    if(mode==='owner'){
        if(location.origin!=='https://www.bilibili.com'||!location.pathname.startsWith('/video/'))return '';
        for(const a of all('a.up-name,a.up-avatar,.up-info-container a[href*="space.bilibili.com"],.membersinfo-upcard a[href*="space.bilibili.com"]')){
            const id=profile(a);if(id)return id;
        }
        return '';
    }
    if(window.__tvLeaving)return null;
    const search=mode==='search', posts=mode==='posts';
    const home=mode==='videos'&&location.pathname.replace(/\/$/,'')==='/'+key;
    if(search ? location.origin!=='https://search.bilibili.com'||location.pathname!=='/upuser'||new URL(location.href).searchParams.get('keyword')!==key
              : location.origin!=='https://space.bilibili.com'||!home&&location.pathname.replace(/\/$/,'')!=='/'+key+(posts?'/dynamic':'/upload/video'))return null;
    if(document.querySelector('.geetest_panel,#risk-captcha-app,.mini-style-body'))return {Blocked:true};
    const next=all('.vui_pagenation--btn-side').find(b=>b.textContent.trim()==='下一页');
    const canNext=!!next&&!next.disabled&&!next.matches('.vui_button--disabled,[aria-disabled=true]');
    const filters=all(home?'.video-section .radio-filter__item':'.video-order-filter .radio-filter__item');
    const order=filters.find(n=>n.classList.contains('radio-filter__item--active'))?.textContent.trim();
    if(action==='next'){
        if(posts){
            window.scrollTo(0,document.documentElement.scrollHeight);
            window.dispatchEvent(new Event('scroll'));return true;
        }
        if(!canNext)return false;
        next.click();return true;
    }
    if(action==='popular'||action==='latest'){
        const radio=filters.find(n=>n.textContent.trim()===(action==='popular'?'最多播放':'最新发布'));
        if(!radio)return false;
        radio.click();return true;
    }
    const Items=[];
    const video='a[href*="/video/BV"],a[href*="/video/av"]';
    if(search){
        for(const card of all('.b-user-info-card')){
            const id=profile(card.querySelector('a[href*="space.bilibili.com/"]'));
            const title=text('h2',card);if(!id||!title)continue;
            const details=text('.user-content p',card),bio=text('.user-content p span',card);
            Items.push({Id:id,Title:title.slice(0,80),Meta:details.replace(bio,'').trim().slice(0,100),
                Body:bio.slice(0,220),Image:card.querySelector('img.bili-avatar-face')?.src||''});
        }
    }else if(posts){
        window.__tvAlbumPending=false;
        const album=/*album*/;
        for(const node of all('.bili-dyn-item')){
            const body=node.querySelector('.bili-dyn-item__body');if(!body)continue;
            const content=(body.innerText||body.textContent||'').trim();
            const title=text('.bili-dyn-card-video__title,.dyn-card-opus__title,.bili-dyn-card-article__title,.bili-rich-text',body)||content.split('\n')[0]||'图片动态';
            const link=body.querySelector('a.bili-dyn-card-video')||body.querySelector(video);
            Items.push({Pictures:album(body),Title:title.slice(0,250),Body:content.slice(0,8000),Meta:text('.bili-dyn-time',node).slice(0,80),Url:link?.href||''});
        }
        if(window.__tvAlbumPending)return null;
    }else{
        for(const card of all(home?'.video-section .bili-video-card':'.bili-video-card')){
            const a=card.querySelector(video),title=text('.bili-video-card__title',card)||a?.title;
            if(!a||!title)continue;
            const stats=all('.bili-cover-card__stat',card);
            Items.push({Title:title.slice(0,240),Url:a.href,Views:stats[0]?.textContent.trim()||'',
                Meta:text('.bili-video-card__subtitle',card).slice(0,40),Duration:stats[2]?.textContent.trim()||''});
        }
    }
    const Empty=!Items.length&&all(posts?'.bili-dyn-list-empty':'.search-empty,.vui_empty,.no-data,.bili-search-empty').some(e=>e.offsetHeight>0);
    return {Items,Name:text('.upinfo-detail__top .nickname,.nickname').slice(0,80),
        Next:!Items.length||home?false:posts?!document.querySelector('.bili-dyn-list__end'):canNext,Popular:order==='最多播放',Empty,
        Blocked:!Items.length&&/特殊原因无法请求|访问过于频繁|请完成验证|账号已注销|用户不存在/.test(document.body?.innerText||'')};
}
