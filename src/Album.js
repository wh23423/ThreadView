body => {
    const pictures=new Set();
    const scope='.bili-album,.dyn-card-opus__pics,.bili-dyn-card-pic,.bili-dyn-card-draw,.opus-module-content__paragraph--pic';
    const add=raw=>{
        if(!raw||raw.startsWith('data:'))return false;
        try{
            const url=new URL(raw,location.href);
            if(!['http:','https:'].includes(url.protocol)||!/^i\d+\.hdslb\.com$/.test(url.hostname)||
               !url.pathname.startsWith('/bfs/')||/\/(face|emote|garb|emoji|static)\//.test(url.pathname))return false;
            pictures.add('https://'+url.hostname+url.pathname.split('@')[0]);
            return true;
        }catch{return false;}
    };
    for(const el of body.querySelectorAll('img,source,[style*="background-image"],[data-src]')){
        if(el.closest('.bili-dyn-card-video,.bili-rich-text-emoji,.bili-avatar,.bili-album__watch'))continue;
        const urls=[el.dataset.src,el.dataset.original,el.currentSrc,el.getAttribute('src'),
            (el.srcset||el.dataset.srcset||'').split(/[\s,]/)[0],el.style.backgroundImage.match(/url\(["']?([^"')]+)/)?.[1]];
        if(el.closest(scope)||urls.some(v=>v&&/\/bfs\/(new_dyn|album|article)\//.test(v)))urls.some(add);
    }
    // Bring lazy image placeholders into the offscreen browser viewport before the next read.
    const slots=body.querySelectorAll('.bili-album__preview__picture');
    if(slots.length>pictures.size&&!body.dataset.tvScrolled){
        body.dataset.tvScrolled='1';
        body.scrollIntoView({block:'center',behavior:'instant'});
        window.__tvAlbumPending=true;
    }
    return [...pictures].slice(0,36);
}
