(()=>{'use strict';if(window.__maJellyfinBridge)return;window.__maJellyfinBridge=true;
if(new URLSearchParams(location.search).get('ma_bridge_test')==='1')document.addEventListener('play',e=>{if(e.target instanceof HTMLMediaElement)e.target.muted=true;},true);
let attempts=0;const start=async()=>{const api=window.ApiClient;if(!api){if(++attempts<60)setTimeout(start,500);return;}
try{await api.getJSON(api.getUrl('MusicAssistantBridge/Status'));}catch{return;}
const button=document.createElement('button');button.textContent='Music Assistant';button.className='raised emby-button';button.style.cssText='position:fixed;right:20px;bottom:90px;z-index:1100;border-radius:24px;padding:12px 18px;background:#156b75;color:white;border:1px solid #5b9aa2;cursor:pointer';button.setAttribute('aria-label','Open Music Assistant search');document.body.append(button);
button.onclick=()=>{const d=document.createElement('dialog');d.style.cssText='background:#18252b;color:#fff;border:1px solid #52747d;border-radius:14px;padding:24px;width:min(440px,85vw)';
const title=document.createElement('h2');title.textContent='Music Assistant';const note=document.createElement('p');note.textContent='Browse your library or search Music Assistant sources.';
const input=document.createElement('input');input.placeholder='Artist, album, song or playlist';input.setAttribute('aria-label','Search Music Assistant');input.maxLength=200;input.style.cssText='width:100%;box-sizing:border-box;padding:12px;margin:12px 0;background:#293d45;color:white;border:1px solid #69878f;border-radius:6px';
const status=document.createElement('p');status.setAttribute('role','status');const search=document.createElement('button');search.textContent='Search';const library=document.createElement('button');library.textContent='Open music library';const close=document.createElement('button');close.textContent='Close';for(const b of [search,library,close]){b.className='raised emby-button';b.style.cssText='margin:6px;padding:10px;cursor:pointer';}
const open=async(find)=>{search.disabled=library.disabled=true;status.textContent=find?'Searching…':'Opening…';try{
if(find){const term=input.value.trim();if(!term){input.focus();status.textContent='Enter something to search for.';return;}await api.ajax({type:'POST',url:api.getUrl('MusicAssistantBridge/Search'),contentType:'application/json',data:JSON.stringify({Query:term})});}
const channels=await api.getJSON(api.getUrl('Channels',{userId:api.getCurrentUserId()}));const channel=channels.Items.find(x=>x.Name==='Music Assistant');if(!channel)throw Error('The Music Assistant channel is not available for this account.');let id=channel.Id;
if(find){const folders=await api.getJSON(api.getUrl('Channels/'+id+'/Items',{userId:api.getCurrentUserId()}));const folder=folders.Items.find(x=>x.Name==='Search results');if(!folder)throw Error('Search folder is unavailable.');id=folder.Id;}
location.hash='#/list?parentId='+encodeURIComponent(id)+'&serverId='+encodeURIComponent(channel.ServerId||'');d.close();
}catch(e){status.textContent=e.message||'Music Assistant could not be reached.';}finally{search.disabled=library.disabled=false;}};
search.onclick=()=>open(true);library.onclick=()=>open(false);close.onclick=()=>d.close();input.onkeydown=e=>{if(e.key==='Enter')open(true);};d.onclose=()=>d.remove();d.append(title,note,input,search,library,close,status);document.body.append(d);d.showModal();input.focus();};};
if(document.body)start();else document.addEventListener('DOMContentLoaded',start);
})();
