namespace ThreadView;

static class PageScripts
{
    // These scripts are only used on allowlisted www/search pages, never the passport window.
    public const string List="""
    (()=>{
      if (!['https://www.bilibili.com','https://search.bilibili.com'].includes(location.origin)) return null;
      const logged=!!document.querySelector('.header-avatar-wrap a[href*="space.bilibili.com/"],a.header-entry-mini[href*="space.bilibili.com/"],.header-entry-mini a[href*="space.bilibili.com/"]');
      const guest=document.querySelector('#biliMainHeader,.bili-header,.bili-header__bar')?.innerText.includes('登录');
      const items=[],seen=new Set();
      for(const card of document.querySelectorAll('.bili-video-card,.video-card,.video-card-reco,.video-card-common,.popular-video-card,.rank-item')){
         const a=card.querySelector('a[href*="/video/BV"],a[href*="/video/av"]');
         if(!a || seen.has(a.pathname))continue;
         const txt=s=>card.querySelector(s)?.textContent?.trim()||'';
         const title=txt('h3,.video-name,.title,.bili-video-card__info--tit')||a.title;
         if(!title)continue;
         const author=txt('.bili-video-card__info--author,.bili-video-card__info--owner .bili-video-card__info--author,.up-name,.up-name__text,.name')||
           card.querySelector('a[href*="space.bilibili.com"]')?.textContent?.replace(/·.*$/,'').trim()||'';
         items.push({Title:title.slice(0,220),Author:author.slice(0,60),Time:txt('.bili-video-card__stats__duration,.duration,.video-duration').slice(0,15),Url:a.href.slice(0,2000)});
         seen.add(a.pathname);if(items.length>=160)break;
      }
      return {SignedIn:logged?true:guest?false:null,Items:items,
         Check:!!document.querySelector('#risk-captcha-app,.geetest_panel')||document.title.includes('验证码'),
         Empty:!!document.querySelector('.empty-state,.search-empty,.bili-search-empty')};
    })()
    """;
    public const string Focus="""
    (()=>{
      if (location.origin!=='https://www.bilibili.com'||!location.pathname.startsWith('/video/')) return false;
      if(document.querySelector('.mini-style-body,.geetest_panel,#risk-captcha-app'))return 'login';
      const player=document.querySelector('#bilibili-player');
      if(!player||!player.querySelector('video')||document.querySelector('#risk-captcha-app'))return false;
      if(document.getElementById('threadview-focus'))return true;
      const watch=new MutationObserver(()=>{
        if(!document.getElementById('threadview-focus')){watch.disconnect();return;}
        if(document.querySelector('.mini-style-body,.geetest_panel,#risk-captcha-app')){
          document.getElementById('threadview-focus')?.remove();watch.disconnect();
          window.dispatchEvent(new Event('resize'));
        }
      });watch.observe(document.body,{childList:true,subtree:true});
      const style=document.createElement('style');
      style.id='threadview-focus';
      style.textContent=`
        html.tv-dim #bilibili-player video{filter:saturate(.25) brightness(.78)!important}
        html.tv-mini #bilibili-player .bpx-player-sending-area{display:none!important}
        html.tv-mini #bilibili-player .bpx-player-primary-area{height:100%!important}
        html,body{overflow:hidden!important;min-width:0!important;background:#101010!important}
        #bilibili-player{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;max-width:none!important;max-height:none!important;min-width:0!important;min-height:0!important;margin:0!important;z-index:2147483645!important;background:#111!important}
        /* Scrolling to comments puts the site's player in a draggable, fixed-position
           mini mode. Keep it inside our preview even when the site writes inline offsets. */
        #bilibili-player .bpx-player-container{
          position:relative!important;inset:0!important;margin:0!important;transform:none!important;
          width:100%!important;height:100%!important;min-width:0!important;min-height:0!important;
          max-width:none!important;max-height:none!important;box-sizing:border-box!important;
          border-radius:0!important;box-shadow:none!important;transition:none!important
        }
        #bilibili-player .bpx-player-video-wrap video{object-fit:contain!important}
        html.tv-stretch #bilibili-player video{object-fit:fill!important;width:100%!important;height:100%!important}
        body *:not(:has(#bilibili-player)):not(#bilibili-player):not(#bilibili-player *){visibility:hidden!important}
        body *:has(#bilibili-player){transform:none!important;contain:none!important;overflow:visible!important;min-width:0!important}
      `;
      document.head.append(style);window.dispatchEvent(new Event('resize'));return true;
    })()
    """;
    public const string Danmaku="""
    (({enabled,opacity,area})=>{
        const player=document.querySelector('#bilibili-player');
        const style=document.getElementById('threadview-focus');
        if(!player||!style||location.origin!=='https://www.bilibili.com')return false;
        let sheet=document.getElementById('threadview-dm');
        if(!sheet){
            sheet=document.createElement('style');
            sheet.id='threadview-dm';
            document.head.append(sheet);
        }
        // Limit only the rendered layer. Keep subtitles, playback controls and comments intact.
        sheet.textContent=`#bilibili-player .bpx-player-render-dm-wrap {
            opacity:${enabled?opacity/100:0}!important;
            ${enabled?'':'visibility:hidden!important;pointer-events:none!important'}
        }
        #bilibili-player .bpx-player-render-dm-wrap > :is(.bpx-player-dm-mask-wrap,.bpx-player-bas-dm-wrap,.bpx-player-cmd-dm-wrap){
            ${area<100?'clip-path:inset(0 0 '+(100-area)+'% 0)!important;':''}
        }`;
        clearTimeout(window.__tvDmRetry);
        if(!enabled)return true;
        const activate=(n)=>{
            if(!sheet.isConnected||!style.isConnected)return;
            const input=player.querySelector('.bpx-player-dm-switch input[type=checkbox]');
            if(input&&!input.disabled){
                if(!input.checked)input.click();
            }else if(n>0)window.__tvDmRetry=setTimeout(()=>activate(n-1),300);
        };
        activate(10);
        return !!player.querySelector('.bpx-player-render-dm-wrap,.bpx-player-dm-switch');
    })
    """;
    public const string Preview="""
    ((small,dim,show,play,mute,volume,stretch)=>{
        if(location.origin!=='https://www.bilibili.com'||!location.pathname.startsWith('/video/'))return false;
        const root=document.documentElement;
        root.classList.toggle('tv-mini',small);
        root.classList.toggle('tv-dim',small&&dim);
        root.classList.toggle('tv-stretch',small&&stretch);
        if(!window.__tvGuard){
            window.__tvGuard=true;
            const input=e=>{if(e.isTrusted&&!window.__tvHold)window.__tvInputTime=performance.now()};
            for(const type of ['pointerdown','pointerup','keydown','wheel'])document.addEventListener(type,input,true);
            document.addEventListener('volumechange',e=>{
                const v=e.target;
                if(window.__tvHold||v!==document.querySelector('#bilibili-player video')||
                   performance.now()-(window.__tvInputTime??-5000)>1500)return;
                window.__tvAudioChange=[Math.round(v.volume*100),v.muted];
            },true);
            document.addEventListener('play',event=>{
                if(window.__tvHold&&event.target instanceof HTMLMediaElement)event.target.pause();
            },true);
        }
        window.__tvHold=!show;
        if(!show){
            document.querySelectorAll('video,audio').forEach(v=>v.pause());
            const video=document.querySelector('#bilibili-player video');
            if(video)video.volume=volume;
            if(document.fullscreenElement)document.exitFullscreen().catch(()=>{});
        }else{
            if(!document.getElementById('threadview-focus'))return 'login';
            const v=document.querySelector('#bilibili-player video');
            if(v){
                window.__tvInputTime=-5000;
                window.__tvAudioChange=null;
                v.volume=volume;
                v.muted=mute;
            }
            if(play&&!document.querySelector('.mini-style-body,.geetest_panel,#risk-captcha-app'))document.querySelector('#bilibili-player video')?.play().catch(()=>{});
        }
        window.dispatchEvent(new Event('resize'));return true;
    })
    """;
    public const string Unfocus="window.__tvHold=false;document.getElementById('threadview-dm')?.remove();document.documentElement.classList.remove('tv-mini','tv-dim','tv-stretch');document.getElementById('threadview-focus')?.remove();window.dispatchEvent(new Event('resize'))";
    public const string Pause="(()=>{document.querySelectorAll('video,audio').forEach(v=>v.pause());if(document.fullscreenElement)document.exitFullscreen().catch(()=>{});return ![...document.querySelectorAll('video,audio')].some(v=>!v.paused)})()";
}
