(id, token, details=false) => {
    if(!['https://www.bilibili.com','https://search.bilibili.com','https://space.bilibili.com','https://t.bilibili.com'].includes(location.origin))return null;
    if(!/^(BV[0-9A-Za-z]{10}|av[0-9]{1,18})$/.test(id))return null;
    const read=v=>{
        if(!v||!v.stat||(v.bvid!==id&&'av'+v.aid!==id))return null;
        const n=x=>Number.isSafeInteger(x)&&x>=0?x:null;
        return {Date:n(v.pubdate),Views:n(v.stat.view),Likes:n(v.stat.like),Coins:n(v.stat.coin),Title:(v.title||'').slice(0,220),
            Favorites:n(v.stat.favorite),Shares:n(v.stat.share),Replies:n(v.stat.reply),Danmaku:n(v.stat.danmaku),
            Owner:(v.owner?.name||'').slice(0,100),Pages:n(v.videos)||v.pages?.length||null,Bvid:v.bvid};
    };
    const local=read(window.__INITIAL_STATE__?.videoData);
    if(local)return local;
    const key=id.startsWith('BV')?'bvid='+id:'aid='+id.slice(2);
    const request=window[details?'__tvDetailStats':'__tvStats']={token};
    fetch('https://api.bilibili.com/x/web-interface/view?'+key,{credentials:'include',signal:AbortSignal.timeout(5000)})
        .then(async response=>{
            if(!response.ok)return {Limited:[403,412,429].includes(response.status)};
            const result=await response.json();
            return read(result.data)||{Limited:[-352,-412,-509,-403].includes(result.code)};
        }).then(data=>request.result=data).catch(()=>request.result={});
    return false;
}
