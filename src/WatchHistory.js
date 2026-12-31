(token,cursor) => {
    if(location.origin!=='https://www.bilibili.com'||!/^\/history\/?$/.test(location.pathname))return null;
    const request=window.__tvHistory={token};
    const params=new URLSearchParams({type:'archive',ps:'30'});
    if(cursor){
        params.set('max',cursor.Max);
        params.set('view_at',cursor.ViewAt);
        params.set('business',cursor.Business);
    }
    const integer=x=>Number.isSafeInteger(x)&&x>0?x:0;
    const seconds=x=>Math.min(integer(x),9999999);
    const label=x=>typeof x==='string'?x.trim().slice(0,300):'';
    const parse=result=>{
        if(result.code===-101)return {Login:true};
        const data=result.data;
        if(result.code!==0||!Array.isArray(data?.list))return {Error:true};
        const Items=[];
        for(const item of data.list){
            const h=item?.history;
            if(h?.business!=='archive'||!label(item.title))continue;
            const id=/^BV[0-9a-zA-Z]{10}$/.test(h.bvid)?h.bvid:integer(h.oid)?'av'+h.oid:'';
            if(!id)continue;
            const page=integer(h.page)||1;
            if(page>9999999)continue;
            const duration=seconds(item.duration);
            const progress=seconds(item.progress);
            const done=item.progress===-1||duration>0&&progress>=duration;
            const args=new URLSearchParams();
            if(page>1)args.set('p',page);
            if(!done&&progress>0)args.set('t',progress);
            const url='https://www.bilibili.com/video/'+id+'/'+(args.size?'?'+args:'');
            Items.push({Title:label(item.title),Author:label(item.author_name),Body:label(h.part),Time:'',Url:url,
                Watch:{At:integer(item.view_at),Page:page,Seconds:progress,Duration:duration,Done:done}});
        }
        const c=data.cursor;
        const Cursor=data.list.length&&integer(c?.max)&&integer(c.view_at)?
            {Max:String(c.max),ViewAt:String(c.view_at),Business:label(c.business)||'archive'}:null;
        return {Items,Cursor};
    };
    fetch('https://api.bilibili.com/x/web-interface/history/cursor?'+params,
        {credentials:'include',cache:'no-store',signal:AbortSignal.timeout(9000)})
        .then(r=>r.ok?r.json():Promise.reject()).then(parse)
        .then(result=>request.result=result).catch(()=>request.result={Error:true});
    return true;
}
