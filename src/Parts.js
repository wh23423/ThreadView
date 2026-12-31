(token)=>{
    if(location.origin!=='https://www.bilibili.com')return false;
    const id=location.pathname.split('/')[2];
    if(!/^(BV[0-9A-Za-z]{10}|av[0-9]{1,18})$/.test(id))return false;
    const page=Number(new URL(location.href).searchParams.get('p'))||1;
    const task=window.__tvParts={token};
    const get=async path=>{
        const response=await fetch('https://api.bilibili.com/x/'+path,{credentials:'include',signal:AbortSignal.timeout(4500)});
        return response.ok?(await response.json()).data:null;
    };
    const integer=x=>Number.isFinite(+x)&&x>=0&&x<1e7?Math.floor(x):0;
    const matches=v=>v&&(v.bvid===id||'av'+v.aid===id)&&Array.isArray(v.pages)&&v.pages.length;
    (async()=>{
        let v=window.__INITIAL_STATE__?.videoData;
        if(!matches(v))v=await get('web-interface/view?'+(id.startsWith('BV')?'bvid='+id:'aid='+id.slice(2)));
        if(!matches(v))return null;
        const parts=v.pages.slice(0,5000).map((p,i)=>({Page:integer(p.page)||i+1,
            Name:String(p.part||'').slice(0,200),Duration:integer(p.duration)}));
        const cid=v.pages.find(p=>+p.page===page)?.cid;
        const result={Page:page,Parts:parts,Chapters:[]};
        task.result=result;
        let points=v.view_points;
        if(!Array.isArray(points)&&Number.isSafeInteger(cid)&&Number.isSafeInteger(v.aid))
            points=(await get('player/v2?aid='+v.aid+'&cid='+cid))?.view_points;
        if(Array.isArray(points))result.Chapters=points.slice(0,500).map(p=>({
            Start:integer(p.from),Name:String(p.content||p.title||'').slice(0,160)})).filter(c=>c.Name);
        return result;
    })().catch(()=>{}).finally(()=>task.done=true);
    return true;
}
