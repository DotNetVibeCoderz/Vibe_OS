/* Peramban: --selftest. A small web server on this machine's own address (a
 * thread), the pages below, and what a person would do with them. */
#include "p.h"
#include <arpa/inet.h>
#include <netinet/in.h>
#include <pthread.h>
#include <stdarg.h>
#include <sys/socket.h>
#include <time.h>
#include <unistd.h>
#include "desktop/browser_history.h"
#include "desktop/search.h"
#include "framebuffer/schedule.h"
#include "netsurf/content.h"
#include <mbedtls/base64.h>
#include <mbedtls/sha1.h>

extern int alerts;
extern char last_alert[256];

static int checks, bad;
static void check(const char *what, bool ok)
{
    checks++;
    if (ok) return;
    bad++;
    fprintf(stderr, "peramban: GAGAL: %s\n", what);
}

/* ---- the pages ----------------------------------------------------------------------- */

#define PORT 8099
#define HOST "http://127.0.0.1:8099"
enum { FILE_SIZE = 300000 };

static const char css[] =
    ":root{--daun:#208040;--dua:var(--daun);--lebar:120px}"
    "*{box-sizing:border-box}body{margin:0;font:16px sans-serif;background:#fff;color:#123}"
    "#kotak{position:absolute;left:20px;top:20px;width:var(--lebar);height:40px;background:var(--dua)}"
    ".gelap #kotak{--dua:rgb(16 32 48)}"
    "#tetap{position:fixed;right:0;top:0;width:40px;height:40px;background:#c03060;z-index:5}"
    "#bawah{position:absolute;left:20px;top:80px;width:60px;height:40px;background:#3060c0;z-index:1}"
    "#atas{position:absolute;left:40px;top:90px;width:60px;height:40px;background:#e0a020;z-index:2}"
    "#hilang{position:absolute;left:200px;top:20px;width:40px;height:40px;background:#000;opacity:0;box-shadow:0 0 9px #000}"
    "#gradien{position:absolute;left:260px;top:20px;width:40px;height:40px;background:linear-gradient(90deg,#102030 0 50%,transparent 50%),linear-gradient(#d04020,#d04020)}"
    "#pudar{position:absolute;left:310px;top:20px;width:40px;height:40px;background:radial-gradient(closest-side,#fff,transparent),#fff}"
    "#tombol{position:absolute;left:20px;top:140px;width:120px;height:36px}"
    "form{position:absolute;left:20px;top:190px;width:400px;margin:0}"
    "#isi{width:200px;height:30px}"
    "main{position:absolute;left:20px;top:260px;width:600px;height:1600px}"
    ".baris{display:flex;gap:10px;width:600px}.baris>i{flex:1;height:20px}.baris>i:nth-child(2){flex:0 0 150px}"
    ".petak{display:grid;grid-template-columns:repeat(3,1fr);gap:15px;width:330px}.petak>b{height:10px}"
    ".susun{display:flex;flex-direction:column;gap:14px;width:50px}.susun>i{height:10px}"
    ".kolom{display:flex;flex-direction:column;width:100px;height:100px}.kolom>:first-child{flex:1}.kolom>:last-child{height:30px}"
    "#hitung{width:calc(50% - 20px)}#pandang{width:50vw}#rapat{white-space:nowrap;width:60px}"
    "#pilih:not(.x):is(p,div)>span:last-of-type{display:block;width:77px}"
    "@media (min-width:300px){#media{width:88px}}@media (min-width:9000px){#media{width:9px}}"
    "@supports (display:grid){#dukung{width:66px}}"
    "@layer dasar{#lapis{width:10px}}#lapis{width:55px}"
    ".induk{&>.anak{width:44px}}";

/* checks in the page's own language: the title tells what failed */
static const char script[] =
    "const gagal=[];let n=0;const T=(nama,benar,isi)=>{n++;if(!benar)gagal.push(nama+(isi===undefined?'':'='+isi))};"
    "const $=s=>document.querySelector(s),W=s=>Math.round($(s).getBoundingClientRect().width),H=s=>Math.round($(s).getBoundingClientRect().height);"
    /* layout */
    "T('variabel',W('#kotak')===120);T('flex',W('.baris>i')===215&&W('.baris>i:nth-child(2)')===150);"
    "T('grid',W('.petak>b')===100&&Math.round($('.petak>b:nth-child(2)').getBoundingClientRect().left-$('.petak').getBoundingClientRect().left)===115);"
    "T('kolom',H('.kolom>:first-child')===70);{const k=document.createElement('div');k.style.cssText='display:flex;flex-direction:column;width:100px';k.innerHTML='<div><div style=width:300px>a</div></div><div style=max-width:40px>b</div><div style=\"align-self:flex-start;width:auto\">c</div>';document.body.append(k);const l=[...k.children].map(e=>e.offsetWidth);T('lebar di kolom',l[0]===100&&l[1]===40&&l[2]<40,l.join());k.remove()}{const t=document.createElement('textarea');t.style.cssText='height:auto;padding:0;border:0;line-height:20px;width:200px';t.value='a';document.body.append(t);const a=t.offsetHeight;t.rows=1;t.value='a\\nb\\nc';{const g=document.createElement('div');g.style.cssText='display:grid;height:100px;grid-template-columns:50px 50px';g.innerHTML='<div style=\"min-height:0;display:flex;flex-direction:column\"><div style=\"overflow-y:auto;flex:1\"><div style=height:300px></div></div></div><div style=min-height:0><div style=height:200px></div></div>';document.body.append(g);const h=[...g.children].map(e=>e.offsetHeight);T('baris petak',h.join()==='100,100',h.join());g.remove()}T('tinggi otomatis',a===40&&t.scrollHeight===60&&getComputedStyle(t).lineHeight==='20px',a+' '+t.scrollHeight+' '+getComputedStyle(t).lineHeight);t.remove()}{const s=document.createElement('select');s.style.position='absolute';document.body.append(s);T('pilihan kosong',s.offsetWidth>10);s.add(new Option('Satu',1));s.options[1]=new Option('Dua',2,false,true);s.options[s.options.length]=new Option('Tiga',3);T('pilihan',s.value==='2'&&s.options.length===3&&s.selectedIndex===1&&s.offsetWidth>30);s.remove(1);T('pilihan dibuang',s.value==='1'&&s.length===2);s.options.length=0;T('pilihan habis',s.options.length===0&&s.selectedIndex===-1);s.remove()}T('jarak kolom',H('.susun')===34);T('nama jendela',typeof hitung==='object'&&hitung===$('#hitung')&&typeof tiada==='undefined');T('calc',W('#hitung')===280);T('vw',Math.abs(W('#pandang')-innerWidth/2)<=1,W('#pandang')+'/'+innerWidth);"
    "T('nowrap',H('#rapat')<30);T('pemilih',W('#pilih>span+span')===77&&W('#pilih>span')<20,W('#pilih>span+span')+' '+W('#pilih>span'));T('media',W('#media')===88);T('supports',W('#dukung')===66);"
    "T('layer',W('#lapis')===55);T('bersarang',W('.anak')===44);T('properti',getComputedStyle($('#kotak')).getPropertyValue('--daun').trim()==='#208040');"
    /* the language */
    "class A{#x=1;static y=2;get x(){return this.#x}};class B extends A{constructor(){super();this.z=3}};const b=new B;"
    "T('kelas',b.x===1&&B.y===2&&b.z===3);T('opsional',b?.tidak?.ada===undefined&&(b.k??'d')==='d');"
    "const{z,...sisa}={z:1,p:2,q:3};T('urai',z===1&&Object.keys(sisa).join()==='p,q');"
    "T('templat',`${[3,1,2].toSorted().map(v=>v*2)}`==='2,4,6');T('regex','2026-12-26'.match(/(?<y>\\d+)-(?<m>\\d+)/).groups.m==='12');"
    "function*g(){yield 1;yield*[2,3]};T('generator',[...g()].at(-1)===3);T('bigint',2n**70n===1180591620717411303424n);"
    "T('map',new Map([['a',1]]).get('a')===1&&[1,[2,[3]]].flat(2).length===3);"
    /* the document */
    "const u=document.createElement('ul');u.innerHTML='<li data-k=\"7\">a<li class=\"p q\">b';$('main').append(u);"
    "T('innerHTML',u.children.length===2&&u.firstChild.dataset.k==='7'&&u.lastChild.classList.contains('q'));"
    "u.insertAdjacentHTML('beforeend','<li>c');T('sisip',u.querySelectorAll('li').length===3&&u.lastElementChild.closest('main')===$('main'));"
    "u.children[1].remove();T('hapus',u.textContent.trim()==='ac');"
    "let kejadian=0;u.addEventListener('halo',e=>kejadian+=e.detail);u.firstChild.dispatchEvent(new CustomEvent('halo',{detail:5,bubbles:true}));T('kejadian',kejadian===5);"
    "T('url',new URL('../x?a=1#z','http://h.id/b/c/').href==='http://h.id/b/x?a=1#z'&&new URLSearchParams('a=1&b=%20c').get('b')===' c');"
    "{const w=document.createElement('div');w.style='position:absolute;left:300px;top:200px;width:90px';w.innerHTML='<div style=\"height:50px;overflow-y:auto\"><p style=\"height:300px\">a</p></div><b style=\"display:block;height:20px\">x</b>';document.body.append(w);"
    "{const d=document.createElement('div');d.style.cssText='display:grid;grid-template-columns:100px;line-height:20px';const p='panjangsekalikatainitidakadaspasinyasamasekali';d.innerHTML='<div>'+p+'</div><div style=overflow-wrap:anywhere>'+p+'</div><div style=word-wrap:break-word>'+p+'</div><div style=word-break:break-all>a '+p+'</div><div style=\"display:grid;grid-template-columns:20px 1fr;overflow-wrap:anywhere\"><i>x</i><span>'+p+'</span></div><div style=overflow-y:auto>a</div>';document.body.append(d);const h=[...d.children].map(e=>e.offsetHeight);"
    "T('kata panjang',h[0]===20&&h[1]>=60&&h[2]===h[1]&&h[3]>=60&&h[4]>h[1]&&d.children[4].lastChild.offsetWidth===80,h.join()+' '+d.children[4].lastChild.offsetWidth);T('overflow berpasangan',getComputedStyle(d.lastChild).overflowX==='auto',getComputedStyle(d.lastChild).overflowX);d.remove()}"
    "const b=w.lastChild,di=()=>{const r=b.getBoundingClientRect();return document.elementFromPoint(r.left+5,r.top+10)===b};const awal=di();w.firstChild.scrollTop=200;{const e=document.createElement('p');e.textContent='baru';w.append(e);T('tetap tergulir',w.firstChild.scrollTop===200,w.firstChild.scrollTop);e.remove()}T('klik di bawah yang digulir',awal&&w.firstChild.scrollTop===200&&di(),awal+','+w.firstChild.scrollTop+','+di()+','+(document.elementFromPoint(b.getBoundingClientRect().left+5,b.getBoundingClientRect().top+10)||{}).tagName);w.remove()}"
    "{const i=document.createElement('textarea');let k=0;i.oninput=()=>k++;document.body.append(i);i.value='dua\\nbaris';i.getBoundingClientRect();i.value='tiga';i.getBoundingClientRect();T('isi dari skrip tanpa input',k===0&&i.value==='tiga',k);i.remove()}"
    "localStorage.setItem('kunci','nilai');T('localStorage',localStorage.getItem('kunci')==='nilai');"
    "const c=document.createElement('canvas');c.width=c.height=8;const x=c.getContext('2d');x.fillStyle='#336699';x.fillRect(2,2,4,4);const px=x.getImageData(3,3,1,1).data;"
    "T('canvas',px[0]===0x33&&px[1]===0x66&&px[2]===0x99&&x.getImageData(0,0,1,1).data[3]===0);"
    "document.cookie='dari=skrip; path=/';T('cookie',document.cookie.includes('dari=skrip')&&document.cookie.includes('dari_server=ya')&&!document.cookie.includes('rahasia'));"
    /* later */
    "addEventListener('mousedown',e=>console.log('turun',e.target.id||e.target.tagName,e.clientX,e.clientY));$('#tombol').onclick=()=>{document.body.classList.add('gelap');alert('ditekan')};"
    "(async()=>{const r=await fetch('/data.json?q=1');const d=await r.json();T('fetch',r.ok&&d.kebun==='Bogor'&&d.angka[2]===3);"
    "const p=await fetch('/kirim',{method:'POST',body:'isi=badan',headers:{'Content-Type':'application/x-www-form-urlencoded'}});T('post',(await p.text())==='isi=badan');"
    "const by=new Uint8Array([0,255,128,0,10]),pu=await fetch('/gema',{method:'PUT',body:by});T('put biner',pu.headers.get('x-cara')==='PUT'&&String(new Uint8Array(await pu.arrayBuffer()))===String(by),pu.headers.get('x-cara'));"
    "const fo=new FormData();fo.append('nama','melati');fo.append('berkas',new File([by],'a.bin',{type:'image/x'}));const mu=await(await fetch('/gema',{method:'POST',body:fo})).text();T('multipart',/name=\"nama\"\\r\\n\\r\\nmelati\\r\\n--/.test(mu)&&/filename=\"a.bin\"\\r\\nContent-Type: image\\/x/.test(mu),mu);"
    "const he=await fetch('/gema',{method:'HEAD'});T('head',he.headers.get('x-cara')==='HEAD'&&(await he.text())==='');"
    "const di=new Uint8Array(await crypto.subtle.digest('SHA-256',new TextEncoder().encode('abc')));T('digest',di.length===32&&di[0]===0xba&&di[31]===0xad);const fi=document.createElement('input');fi.type='file';T('files',fi.files instanceof FileList&&fi.files.length===0&&document.body.files===undefined);"
    "const x=new XMLHttpRequest;await new Promise(f=>{x.onload=f;x.open('GET','/tidak-ada');x.send()});T('xhr',x.status===404);"
    "const ws=new WebSocket('/soket',['lain','gema']),ab=[];ws.binaryType='arraybuffer';let dini='';try{ws.send('x')}catch(e){dini=e.name}"
    "await new Promise(f=>{ws.onclose=e=>{ab.push(e.code,e.reason,e.wasClean);f()};ws.onmessage=e=>{ab.push(typeof e.data==='string'?e.data:e.data.byteLength+':'+new Uint8Array(e.data)[69999]);if(ab.length===3)ws.close(3001,'cukup')};"
    "ws.onopen=()=>{ab.push(ws.protocol);ws.send('caf\\u00e9');const b=new Uint8Array(70000);b[69999]=7;ws.send(b)}});"
    "T('WebSocket',ab.join('|')==='gema|caf\\u00e9|70000:7|3001|cukup|true'&&dini==='InvalidStateError'&&ws.readyState===WebSocket.CLOSED&&ws.bufferedAmount===0,ab.join('|')+dini);"
    "await new Promise(f=>{const w=new WebSocket('ws://'+location.host+'/tidak-ada');let g=0;w.onerror=()=>g++;w.onclose=e=>{T('WebSocket ditolak',g===1&&e.code===1006&&!e.wasClean);f()}});"
    "let ubah=0;new MutationObserver(m=>ubah+=m.length).observe(u,{childList:true});u.append(document.createElement('li'));"
    "await new Promise(f=>setTimeout(f,20));await new Promise(f=>requestAnimationFrame(f));T('observer',ubah===1);{const g=document.createElement('div');g.style.cssText='height:40px;overflow-y:auto';g.innerHTML='<div style=height:300px></div>';document.body.append(g);let n=0;g.onscroll=e=>{n+=e.target===g?1:9};g.scrollTop=100;g.scrollTop=120;await new Promise(f=>setTimeout(f,60));T('event gulir',n===1&&g.scrollTop===120,n+' '+g.scrollTop);g.remove()}"
    "if(document.readyState!=='complete')await new Promise(f=>addEventListener('load',f));T('gambar',$('img').naturalWidth===2,$('img').naturalWidth+'/'+$('img').complete);"
    "await new Promise(f=>{const i=new Image;i.onload=()=>{T('Image',i.naturalWidth===2&&i.complete);f()};i.onerror=()=>{T('Image',false);f()};i.src='/titik.png?1'});"
    "await new Promise(f=>{const i=new Image;i.onload=()=>{T('Image rusak',false);f()};i.onerror=()=>{T('Image rusak',true);f()};i.src='/tidak-ada.png'});"
    "T('srcset',$('#set').naturalWidth===2,$('#set').naturalWidth);"
    "await new Promise(f=>{for(const k of['1','2','3']){const s=document.createElement('script');s.async=false;s.src='/skrip.js?'+k;if(k==='3')s.onload=f;document.head.append(s)}});T('skrip urut',window.urut==='123',window.urut);"
    "await new Promise(f=>setTimeout(f,200));T('preload',W('#nanti')===33,W('#nanti'));T('media=print',W('#cetak')===34,W('#cetak'));"
    "const g=document.createElement('style');g.textContent='#nanti{width:35px}';document.head.append(g);await new Promise(f=>setTimeout(f,150));T('style baru',W('#nanti')===35,W('#nanti'));g.remove();T('style hilang',W('#nanti')===33,W('#nanti'));"
    "const j=document.createElement('style');document.head.append(j);j.sheet.insertRule('#cetak{width:41px}',0);j.sheet.insertRule('#pandang{width:42px}',1);j.sheet.insertRule('@media screen{#dukung{width:43px}}',2);"
    "const v=new CSSStyleSheet();v.replaceSync('#media{width:44px}');document.adoptedStyleSheets=[v];const tunggu=()=>new Promise(f=>setTimeout(f,150));await tunggu();"
    "T('insertRule',W('#cetak')===41&&W('#pandang')===42&&W('#dukung')===43&&j.sheet.cssRules.length===3&&j.sheet.cssRules[0].selectorText==='#cetak',W('#cetak')+','+W('#pandang')+','+W('#dukung'));"
    "T('adoptedStyleSheets',W('#media')===44,W('#media'));j.sheet.cssRules[0].style.width='45px';j.sheet.deleteRule(1);await tunggu();T('aturan diubah',W('#cetak')===45&&W('#pandang')!==42,W('#cetak')+','+W('#pandang'));j.remove();document.adoptedStyleSheets=[];await tunggu();"
    "T('pemilih',document.querySelectorAll('.petak b').length===3&&document.querySelector('div.anak').textContent==='a'&&document.querySelectorAll('i').length===7&&document.querySelector('main > #rapat b').textContent==='satu');"
    "T('Intl',(1234567.5).toLocaleString('id-ID')==='1.234.567,5'&&new Intl.NumberFormat('id-ID',{style:'currency',currency:'IDR'}).format(15000)==='Rp\\u00a015.000'&&new Date(2026,7,17,10,0).toLocaleDateString('id-ID',{weekday:'long',day:'numeric',month:'long',year:'numeric'})==='Senin, 17 Agustus 2026');"
    "T('zona waktu',new Date().getTimezoneOffset()===-420&&Intl.DateTimeFormat().resolvedOptions().timeZone==='Asia/Jakarta',new Date().getTimezoneOffset());"
    "if(history.length===1){const asal=location.href,pn=1,ke=[],p=e=>ke.push(e.type+':'+JSON.stringify(e.state)),h=e=>ke.push(e.type+':'+new URL(e.newURL).hash);addEventListener('popstate',p);addEventListener('hashchange',h);const nanti=()=>new Promise(f=>setTimeout(f,60));"
    "history.replaceState({n:0},'');history.pushState({n:1},'','/bunga/mawar?x=1');T('pushState',location.host==='127.0.0.1:8099'&&location.pathname==='/bunga/mawar'&&location.search==='?x=1'&&history.state.n===1&&history.length===pn+1&&document.URL===location.href,[location.pathname,location.search,JSON.stringify(history.state),history.length,pn,document.URL].join(' '));"
    "history.pushState({n:2},'','melati#atas');T('pushState relatif',new URL(location.href).pathname==='/bunga/melati'&&location.hash==='#atas'&&new URL('a',document.baseURI).pathname==='/bunga/a',location.href);"
    "history.back();await nanti();history.back();await nanti();T('popstate',ke.join()==='popstate:{\"n\":1},popstate:{\"n\":0}'&&location.href===asal&&history.state.n===0,ke.join()+' '+location.href);ke.length=0;"
    "history.go(2);await nanti();T('history.go',history.state.n===2&&location.hash==='#atas',location.href);ke.length=0;location.hash='bawah';await nanti();T('hashchange',ke.join()==='popstate:null,hashchange:#bawah'&&location.hash==='#bawah',ke.join());"
    "let tolak='';try{history.pushState(null,'','http://lain.id/')}catch(e){tolak=e.name}T('pushState situs lain',tolak==='SecurityError',tolak);history.go(-3);await nanti();T('kembali ke asal',location.href===asal,location.href);removeEventListener('popstate',p);removeEventListener('hashchange',h)}"
    "document.title=gagal.length?'gagal: '+gagal.join(', '):'beres '+n})().catch(e=>document.title='gagal: '+e);";

static const char index_page[] =
    "<!DOCTYPE html><html lang=id><head><meta charset=utf-8><title>memuat</title><link rel=stylesheet href=gaya.css>"
    "<link rel=preload as=style href=nanti.css onload=\"this.onload=null;this.rel='stylesheet'\"><link rel=stylesheet media=print href=cetak.css onload=\"this.media='all'\">"
    "<link rel=stylesheet media='(min-width:9000px)' href=besar.css></head><body>"
    "<div id=kotak></div><div id=tetap></div><div id=atas></div><div id=bawah></div><div id=hilang></div><div id=gradien></div><div id=pudar></div><button id=tombol>Tekan</button>"
    "<form action=/cari><input id=isi name=q placeholder=cari><input type=hidden name=h value='1 2'></form>"
    "<main><div class=baris><i></i><i></i><i></i></div><div class=petak><b></b><b></b><b></b></div><div class=kolom><i></i><i></i></div><div class=susun><i></i><i></i></div>"
    "<div id=hitung>a</div><div id=pandang>a</div><div id=rapat><b>satu</b> dua tiga empat</div><div id=pilih><span>a</span><span>b</span></div>"
    "<div id=media>a</div><div id=dukung>a</div><div id=lapis>a</div><div class=induk><div class=anak>a</div></div>"
    "<div id=nanti>a</div><div id=cetak>a</div><img src=titik.png><img id=set srcset='titik.png 1x, salah.png 2x' src=salah.png><p>melati anggrek melati kenanga</p></main><script src=uji.js defer></script></body></html>";

/* what the person does, as the scripts of a page hear it */
static const char events_page[] =
    "<!DOCTYPE html><meta charset=utf-8><title>hilang</title><script>if(localStorage.getItem('kunci')==='nilai')document.title='siap'</script><style>*{margin:0}body{height:3000px}.p{position:absolute;left:0;width:200px;height:40px}</style>"
    "<div id=a class=p style='top:0'><div id=b style='height:40px'>b</div></div><label class=p style='top:50px'><input type=checkbox id=c>setuju</label>"
    "<input id=t class=p style='top:100px'><div id=w class=p style='top:150px'>gulir</div><div id=d class=p style='top:200px'>seret</div>"
    "<form id=f method=post action=/kirim class=p style='top:250px'><input name=nama value=melati style='width:140px'><button id=k type=button style='position:absolute;left:150px;top:0;width:50px;height:40px' onclick=\"document.getElementById('f').submit()\">kirim</button></form>"
    "<form id=g class=p style='top:300px'><input id=h style='width:140px'><button id=j>ok</button></form>"
    "<script>let l=[];const $=i=>document.getElementById(i),n=s=>{l.push(s);document.title=l.join(' ')};addEventListener('blur',e=>{if(e.target===window){l=[];document.title='-'}});"
    "for(const k of ['mouseenter','pointerdown','mousedown','mouseup'])$('a').addEventListener(k,e=>n(k+':'+e.target.id));"
    "document.addEventListener('click',e=>{if(e.target.id==='b')n('tangkap')},true);$('b').onclick=e=>{n('klik'+e.clientX+','+e.clientY+(e.isTrusted?'':'?'))};"
    "window.addEventListener('click',e=>{if(e.target.id==='b')n('jendela'+(document.elementFromPoint(30,20)===$('b')))});$('a').addEventListener('mouseleave',()=>n('pergi'));"
    "$('c').onchange=e=>n('ubah'+e.target.checked);$('t').onfocus=()=>n('fokus');$('t').onblur=()=>n('lepas');"
    "$('t').onkeydown=e=>{if(e.key==='q')e.preventDefault();n(e.code)};$('t').oninput=e=>n('='+e.target.value);$('t').onchange=e=>n('ganti');"
    "$('h').onchange=()=>n('ganti2');$('j').onclick=()=>n('tombol');$('g').onsubmit=e=>{e.preventDefault();n('kirim:'+(e.submitter&&e.submitter.id))};"
    "$('w').addEventListener('wheel',e=>{e.preventDefault();n('roda'+Math.sign(e.deltaY))},{passive:false});$('w').oncontextmenu=()=>{n('menu');return false};"
    "$('d').onpointerdown=e=>e.target.setPointerCapture(e.pointerId);$('d').onpointermove=e=>{if(e.buttons)n(e.clientX+','+e.clientY)};$('d').onlostpointercapture=()=>n('lepas');"
    "</script>";

/* a link within a heading, and addresses that start from the top (single-page sites) */
static const char link_page[] =
    "<!DOCTYPE html><meta charset=utf-8><base href=/><title>taut</title><style>*{margin:0}h3{font:20px/40px sans-serif}</style>"
    "<h3><i>1</i> <a id=x href=tujuan>judul <b id=y>tebal</b> yang panjang</a></h3>"
    "<script>document.onclick=e=>{const a=e.target.closest('a');if(a)e.preventDefault();history.pushState(null,'','jauh/sekali');"
    "document.title=[e.target.id,a&&new URL(a.href).pathname,new URL(document.baseURI).pathname,location.pathname].join(' ')}</script>";

/* components: sizes asked while the page is still read, templates, custom elements, shadow trees */
static const char parts_page[] =
    "<!DOCTYPE html><meta charset=utf-8><title>memuat</title><script async src=/lambat.js></script><style id=z>#k{width:77px;height:18px}kartu-uji{display:block;width:90px}</style>"
    "<template id=t><tr><td>sel</td></tr></template><div id=k></div><kartu-uji nama=satu><b slot=judul>melati</b>anggrek</kartu-uji><table><tbody id=tb></tbody></table><p id=h>caf\303\251 \342\202\254 \360\237\214\277</p><script type=application/json>[\"\303\251\303\251\"]</script>"
    "<script>const gagal=[];let n=0;const T=(nama,benar,isi)=>{n++;if(!benar)gagal.push(nama+(isi===undefined?'':'='+isi))},$=s=>document.querySelector(s);"
    "T('ukuran saat dibaca',$('#k').offsetWidth===77,$('#k').offsetWidth);z.sheet.insertRule('#k{height:44px}',1);T('aturan langsung',$('#k').offsetHeight===44,$('#k').offsetHeight);"
    "z.textContent+='#k{width:61px!important}';T('style langsung',$('#k').offsetWidth===61,$('#k').offsetWidth);"
    "const urut=[];class Kartu extends HTMLElement{static observedAttributes=['nama'];constructor(){super();this.attachShadow({mode:'open'}).innerHTML='<style>i{display:block;width:33px}</style><i>x</i><slot name=judul></slot><slot></slot>'}"
    "connectedCallback(){urut.push('masuk')}disconnectedCallback(){urut.push('keluar')}attributeChangedCallback(a,l,b){urut.push(a+':'+l+'>'+b)}}"
    "customElements.define('kartu-uji',Kartu);const k=$('kartu-uji');k.setAttribute('nama','dua');"
    "T('elemen sendiri',k instanceof Kartu&&urut.join()==='nama:null>satu,masuk,nama:satu>dua',urut.join());"
    "T('shadow',k.shadowRoot.querySelector('i').offsetWidth===33&&document.querySelectorAll('i').length===0&&k.children.length===1,k.shadowRoot.querySelector('i').offsetWidth);"
    "T('slot',k.shadowRoot.querySelector('slot').assignedNodes()[0]===k.querySelector('b')&&k.querySelector('b').assignedSlot.name==='judul');"
    "let siapa;k.shadowRoot.addEventListener('click',e=>siapa=e.target.tagName);document.addEventListener('click',e=>siapa+=e.target.tagName+e.composedPath().length);k.shadowRoot.querySelector('i').click();T('sasaran',siapa==='IKARTU-UJI7',siapa);"
    "k.remove();T('dilepas',urut.at(-1)==='keluar');"
    "const c=t.content.cloneNode(true);T('template',t.childNodes.length===0&&c.firstChild.tagName==='TR'&&document.querySelectorAll('td').length===0);tb.append(c);tb.insertAdjacentHTML('beforeend','<tr><td>a<td>b');"
    "T('tabel',tb.rows.length===2&&tb.rows[1].cells.length===2&&tb.rows[1].cells[1].cellIndex===1,tb.innerHTML);"
    "const w=document.createTreeWalker(tb,NodeFilter.SHOW_TEXT);let j='';while(w.nextNode()){j+=w.currentNode.data;if(j==='sel')w.currentNode.after('+')}T('penjelajah',j==='sel+ab',j);"
    "const g=document.createElementNS('http://www.w3.org/2000/svg','svg');g.innerHTML='<linearGradient/>';T('svg',g.firstChild.tagName==='linearGradient'&&g instanceof SVGElement&&g.namespaceURI.endsWith('svg'));"
    "const d=new DOMParser().parseFromString('<p>dari luar','text/html');document.body.append(d.querySelector('p'));T('dokumen lain',document.body.lastChild.textContent==='dari luar'&&document.body.lastChild.ownerDocument===document);"
    "const h=$('#h');T('huruf',h.textContent==='caf\\u00e9 \\u20ac \\ud83c\\udf3f'&&h.firstChild.length===9&&JSON.parse(document.querySelector('[type=\"application/json\"]').textContent)[0]==='\\u00e9\\u00e9',h.textContent);h.firstChild.insertData(3,'-');h.firstChild.splitText(4);T('potong teks',h.childNodes.length===2&&h.lastChild.data==='\\u00e9 \\u20ac \\ud83c\\udf3f');"
    "const u=(t,s)=>{const e=document.createElement('span');e.style.cssText='font:20px sans-serif;'+s;e.textContent=t;document.body.append(e);const r=e.getBoundingClientRect();e.remove();return r},ar='\\u0627\\u0644\\u0633\\u0644\\u0627\\u0645';"
    "T('huruf bersambung',u(ar,'').width>10&&u(ar,'').width<[...ar].reduce((a,c)=>a+u(c,'').width,0)*.9);T('patah baris',u('\\u6771\\u4eac'.repeat(10),'display:block;width:100px').height>60&&u('anak-anak','display:inline-block;width:60px').height>30);"
    "const ki=document.createElement('p');ki.dir='rtl';ki.innerHTML='<b>'+ar+'</b> <i>'+ar+'</i>';document.body.append(ki);T('kanan ke kiri',ki.children[0].getBoundingClientRect().left>ki.children[1].getBoundingClientRect().left+20&&ki.children[0].getBoundingClientRect().right>300);ki.remove();"
    "window.dalam=0;const q=document.createElement('script');q.textContent=\"h.className='baru';dalam=h.className\";document.body.append(q);T('skrip disisipkan',dalam==='baru',dalam);document.body.append(q.cloneNode(true),q);const e=document.createElement('script');document.body.append(e);e.textContent='dalam=7';T('skrip menyusul',dalam===7,dalam);"
    "document.addEventListener('DOMContentLoaded',()=>{T('async tidak menahan',!window.lambat);addEventListener('load',()=>{T('load menunggu async',window.lambat===1);document.title=gagal.length?'gagal: '+gagal.join(', '):'beres '+n})})</script>";

/* 2 x 2, blue */
static const uint8_t picture[] = {
    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00, 0x02, 0x08, 0x02, 0x00, 0x00,
    0x00, 0xFD, 0xD4, 0x9A, 0x73, 0x00, 0x00, 0x00, 0x0F, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x63, 0x60, 0x60, 0xF8, 0x0F, 0x46, 0x60, 0x0A, 0x00, 0x17, 0xF6, 0x03, 0xFD,
    0xC7, 0x90, 0x8B, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
};

/* ---- the server --------------------------------------------------------------------------- */

static volatile int served;
static char asked[600]; /* the last search */
static char sent[200];

static void answer(int s, const char *status, const char *type, const char *more, const void *body, size_t n)
{
    char head[512];
    int k = snprintf(head, sizeof head, "HTTP/1.1 %s\r\nContent-Type: %s\r\nContent-Length: %zu\r\n%sConnection: close\r\n\r\n", status, type, n, more);
    if (write(s, head, (size_t)k) != k) return;
    for (size_t at = 0; at < n;) {
        ssize_t w = write(s, (const char *)body + at, n - at);
        if (w <= 0) return;
        at += (size_t)w;
    }
}

static bool whole(int s, void *to, size_t n)
{
    for (size_t at = 0; at < n;) {
        ssize_t r = read(s, (char *)to + at, n - at);
        if (r <= 0) return false;
        at += (size_t)r;
    }
    return true;
}

static void frame(int s, int first, const uint8_t *data, size_t n)
{
    uint8_t head[10] = { (uint8_t)first, (uint8_t)(n < 126 ? n : n < 65536 ? 126 : 127) };
    int k = n < 126 ? 2 : n < 65536 ? 4 : 10;
    for (int i = 2; i < k; i++) head[i] = (uint8_t)((uint64_t)n >> 8 * (k - 1 - i));
    if (write(s, head, (size_t)k) != k) return;
    for (size_t at = 0; at < n;) {
        ssize_t w = write(s, data + at, n - at);
        if (w <= 0) return;
        at += (size_t)w;
    }
}

/* a WebSocket that says everything back, bytes in two pieces with a ping between them */
static void echo(int s, const char *q)
{
    const char *key = strcasestr(q, "sec-websocket-key: ");
    char line[80], more[160];
    uint8_t sum[20], accept[40] = "";
    size_t n;
    if (!key || !strcasestr(q, "sec-websocket-protocol: lain, gema\r\n") || !strcasestr(q, "origin: http://")) return;
    snprintf(line, sizeof line, "%.24s258EAFA5-E914-47DA-95CA-C5AB0DC85B11", key + 19);
    mbedtls_sha1((const uint8_t *)line, strlen(line), sum);
    mbedtls_base64_encode(accept, sizeof accept, &n, sum, sizeof sum);
    n = (size_t)snprintf(more, sizeof more, "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: %s\r\nSec-WebSocket-Protocol: gema\r\n\r\n", accept);
    if (write(s, more, n) != (ssize_t)n) return;
    for (;;) {
        uint8_t h[2], x[8], mask[4], *data;
        if (!whole(s, h, 2)) return;
        int k = (h[1] & 127) < 126 ? 0 : (h[1] & 127) == 126 ? 2 : 8;
        n = h[1] & 127;
        if (k) for (n = 0; k; k--) { if (!whole(s, x, 1)) return; n = n << 8 | x[0]; }
        if (n > 1 << 20 || !whole(s, mask, 4) || !(data = malloc(n + 1))) return;
        if (!whole(s, data, n)) { free(data); return; }
        for (size_t i = 0; i < n; i++) data[i] ^= mask[i & 3];
        if ((h[0] & 15) == 2) {
            frame(s, 2, data, n / 3);
            frame(s, 0x89, (const uint8_t *)"?", 1);
            frame(s, 0x80, data + n / 3, n - n / 3);
        } else if ((h[0] & 15) != 10) frame(s, h[0], data, n);
        free(data);
        if ((h[0] & 15) == 8) return;
    }
}

static void serve(int s)
{
    char q[4096], path[600] = "", *body = NULL;
    size_t n = 0, want = 0;
    while (n < sizeof q - 1 && (!body || n - (size_t)(body - q) < want)) {
        ssize_t r = read(s, q + n, sizeof q - 1 - n);
        if (r <= 0) break;
        n += (size_t)r;
        q[n] = 0;
        if (!body && (body = strstr(q, "\r\n\r\n"))) {
            const char *l = strcasestr(q, "content-length:");
            body += 4;
            want = l ? (size_t)atoi(l + 15) : 0;
        }
    }
    sscanf(q, "%*s %599s", path);
    served++;
    const char *html = "text/html; charset=utf-8", *text = "text/plain";
    if (!strcmp(path, "/")) answer(s, "200 OK", html, "Set-Cookie: dari_server=ya; Path=/\r\nSet-Cookie: rahasia=1; Path=/; HttpOnly\r\n", index_page, sizeof index_page - 1);
    else if (!strcmp(path, "/gaya.css")) answer(s, "200 OK", "text/css", "", css, sizeof css - 1);
    else if (!strcmp(path, "/uji.js")) answer(s, "200 OK", "text/javascript", "", script, sizeof script - 1);
    else if (!strcmp(path, "/nanti.css")) answer(s, "200 OK", "text/css", "", "#nanti{width:33px}", 18);
    else if (!strcmp(path, "/cetak.css")) answer(s, "200 OK", "text/css", "", "#cetak{width:34px}", 18);
    else if (!strcmp(path, "/besar.css")) answer(s, "200 OK", "text/css", "", "#media{width:5px}", 17);
    else if (!strcmp(path, "/komponen")) answer(s, "200 OK", html, "", parts_page, sizeof parts_page - 1);
    else if (!strcmp(path, "/lambat.js")) {
        nanosleep(&(struct timespec){ 0, 600000000 }, NULL);
        answer(s, "200 OK", "text/javascript", "", "window.lambat=1", 15);
    }
    else if (!strncmp(path, "/skrip.js?", 10)) {
        char t[80];
        if (path[10] == '1') nanosleep(&(struct timespec){ 0, 60000000 }, NULL);
        answer(s, "200 OK", "text/javascript", "", t, (size_t)snprintf(t, sizeof t, "window.urut=(window.urut||'')+'%c'", path[10]));
    } else if (!strncmp(path, "/titik.png", 10)) answer(s, "200 OK", "image/png", "", picture, sizeof picture);
    else if (!strncmp(path, "/data.json", 10)) answer(s, "200 OK", "application/json", "", "{\"kebun\":\"Bogor\",\"angka\":[1,2,3]}", 33);
    else if (!strcmp(path, "/kirim") && (body && snprintf(sent, sizeof sent, "%s", body), true)) answer(s, "200 OK", text, "", body ? body : "", body ? n - (size_t)(body - q) : 0);
    else if (!strcmp(path, "/gema")) {
        char more[60];
        snprintf(more, sizeof more, "X-Cara: %.*s\r\n", (int)strcspn(q, " "), q);
        answer(s, "200 OK", text, more, body ? body : "", body && strncmp(q, "HEAD", 4) ? n - (size_t)(body - q) : 0);
    }
    else if (!strcmp(path, "/soket")) echo(s, q);
    else if (!strcmp(path, "/alih")) answer(s, "302 Found", text, "Location: /tujuan\r\n", "", 0);
    else if (!strcmp(path, "/tujuan")) answer(s, "200 OK", html, "", "<title>Tujuan</title><p>sampai", 30);
    else if (!strcmp(path, "/lebar")) {
        static const char lebar[] = "<title>Lebar</title><style>body{margin:0;background:#208040}@media(max-width:500px){body{background:#c03060}}</style><p>jendela";
        answer(s, "200 OK", html, "", lebar, sizeof lebar - 1);
    }
    else if (!strcmp(path, "/dalam/taut")) answer(s, "200 OK", html, "", link_page, sizeof link_page - 1);
    else if (!strcmp(path, "/kejadian")) answer(s, "200 OK", html, "", events_page, sizeof events_page - 1);
    else if (!strcmp(path, "/kue")) {
        const char *c = strcasestr(q, "\r\ncookie:");
        char t[300];
        int k = snprintf(t, sizeof t, "<title>%s%s%s</title>", c && strstr(c, "dari_server=ya") ? "S" : "-", c && strstr(c, "rahasia=1") ? "R" : "-", c && strstr(c, "dari=skrip") ? "J" : "-");
        answer(s, "200 OK", html, "", t, (size_t)k);
    } else if (!strncmp(path, "/cari", 5)) {
        snprintf(asked, sizeof asked, "%s", path);
        answer(s, "200 OK", html, "", "<title>Hasil</title>hasil", 25);
    } else if (!strcmp(path, "/berkas.bin")) {
        uint8_t *f = malloc(FILE_SIZE);
        if (!f) return;
        for (int i = 0; i < FILE_SIZE; i++) f[i] = (uint8_t)(i * 7 + (i >> 8));
        answer(s, "200 OK", "application/octet-stream", "Content-Disposition: attachment; filename=\"UJI.BIN\"\r\n", f, FILE_SIZE);
        free(f);
    } else answer(s, "404 Not Found", html, "", "<title>Tidak ada</title>tidak ada", 33);
}

static void *server(void *p)
{
    int l = (int)(intptr_t)p;
    for (;;) {
        int s = accept(l, NULL, NULL);
        if (s < 0) return NULL;
        serve(s);
        shutdown(s, SHUT_WR);
        close(s);
    }
}

static bool server_start(void)
{
    struct sockaddr_in in = { .sin_family = AF_INET, .sin_port = htons(PORT), .sin_addr.s_addr = htonl(INADDR_LOOPBACK) };
    int l = socket(AF_INET, SOCK_STREAM, 0);
    pthread_t t;
    return l >= 0 && !bind(l, (void *)&in, sizeof in) && !listen(l, 8) && !pthread_create(&t, NULL, server, (void *)(intptr_t)l);
}

/* ---- a person ------------------------------------------------------------------------------- */

static bool pump(int most, bool (*until)(void))
{
    int64_t end = now_ms() + most;
    do {
        schedule_run();
        ui_tick();
        if (ui_draw()) win_flush();
        if (until && until()) return true;
        nanosleep(&(struct timespec){ 0, 3000000 }, NULL);
    } while (now_ms() < end);
    return false;
}
static bool loaded(void) { return current && !current->loading; }
static bool judged(void) { return current && current->title && (!strncmp(current->title, "beres", 5) || !strncmp(current->title, "gagal", 5)); }
static bool alerted(void) { return alerts > 0; }
static bool searched(void) { return asked[0] != 0 && loaded(); }
static bool posted(void) { return sent[0] && loaded(); }
static bool kept(void) { return loads && loads->state; }

static bool go(const char *address)
{
    if (!current || !view_go(current, address)) return false;
    current->loading = true;
    bool ok = pump(20000, loaded);
    pump(40, NULL);
    return ok;
}
static bool titled(const char *s) { return current && current->title && !strcmp(current->title, s); }
static bool ready(void) { return titled("siap"); }
static uint32_t pixel(int x, int y) /* of the page's visible part */
{
    struct box b = ui_page();
    x += b.x;
    y += b.y;
    return x < 0 || y < 0 || x >= win.w || y >= win.h ? 0xFFFFFFFF : win.px[y * win.w + x] & 0xFFFFFF;
}
static void click(int x, int y)
{
    struct box b = ui_page();
    ui_event(&(struct event){ .kind = EV_DOWN, .x = b.x + x, .y = b.y + y });
    ui_event(&(struct event){ .kind = EV_UP, .x = b.x + x, .y = b.y + y });
}
static void type(const char *s) { for (; *s; s++) ui_event(&(struct event){ .kind = EV_KEY, .key = (unsigned char)*s }); }

static void at(int kind, int x, int y) { struct box b = ui_page(); ui_event(&(struct event){ .kind = kind, .x = b.x + x, .y = b.y + y }); }
/* the title says what the page heard since the last question */
static void heard(const char *what, const char *want)
{
    pump(60, NULL);
    bool ok = titled(want);
    if (!ok) printf("peramban: %s: terdengar '%s', bukan '%s'\n", what, current && current->title ? current->title : "", want);
    check(what, ok);
    page_tell(current, "blur"); /* the page forgets what it heard */
}

static void events(void)
{
    if (!go(HOST "/kejadian") || !pump(5000, ready)) { check("localStorage bertahan ke halaman berikutnya", false); return; }
    at(EV_MOVE, 30, 20);
    click(30, 20);
    heard("kejadian tetikus", "mouseenter:a pointerdown:b mousedown:b mouseup:b tangkap klik30,20 jendelatrue");
    click(100, 70);
    heard("klik pada label", "pergi ubahtrue");
    click(100, 120);
    type("aqb");
    heard("papan ketik", "fokus KeyA =a KeyQ KeyB =ab");
    click(60, 310);
    type("a\r");
    heard("Enter mengirim formulir", "ganti lepas ganti2 tombol kirim:j");
    struct box b = ui_page();
    ui_event(&(struct event){ .kind = EV_WHEEL, .x = b.x + 30, .y = b.y + 170, .dy = -1 });
    ui_event(&(struct event){ .kind = EV_BUTTON_DOWN, .x = b.x + 30, .y = b.y + 170, .button = 1 });
    pump(300, NULL);
    check("roda ditahan halaman", current->sy == 0);
    heard("roda dan klik kanan", "roda1 menu");
    at(EV_DOWN, 30, 220);
    at(EV_MOVE, 90, 260);
    at(EV_UP, 90, 260);
    heard("seret dengan penunjuk", "90,260 lepas");
    sent[0] = 0;
    click(180, 262);
    check("POST dari skrip", pump(10000, posted) && !strcmp(sent, "nama=melati"));
}

static void addresses(void)
{
    static const struct { const char *typed, *want; } t[] = {
        { "contoh.id", "https://contoh.id" }, { " https://a.b/c ", "https://a.b/c" }, { "localhost:80/x", "http://localhost:80/x" }, { "10.0.2.2", "http://10.0.2.2" },
        { "bz://tentang/", "bz://tentang/" }, { "/disk/X.HTM", "file:///disk/X.HTM" },
    };
    for (unsigned i = 0; i < sizeof t / sizeof *t; i++) {
        char *a = address_of(t[i].typed);
        check(t[i].typed, a && !strcmp(a, t[i].want));
        free(a);
    }
    char *a = address_of("kebun raya & bogor");
    check("kata yang dicari", a && strstr(a, "kebun") && strstr(a, "%26") && !strchr(a, ' '));
    free(a);
}

int self_test(void)
{
    int64_t began = now_ms();
    check("jendela", win.px && win.w > 300);
    addresses();
    if (!server_start()) { check("peladen uji", false); return 1; }

    /* the big page: its style sheet, its script, what they do together */
    check("tab", view_open(HOST "/", true) != NULL && current);
    if (!current) return 1;
    current->loading = true;
    check("memuat", pump(30000, judged));
    check(current->title ? current->title : "judul", current->title && !strncmp(current->title, "beres", 5));
    pump(60, NULL);
    check("warna variabel", pixel(30, 30) == 0x208040);
    check("z-index", pixel(50, 100) == 0xE0A020 && pixel(25, 85) == 0x3060C0);
    check("position: fixed", pixel(page.w - 10, 10) == 0xC03060);
    check("opacity: 0", pixel(220, 40) == 0xFFFFFF && pixel(197, 40) == 0xFFFFFF);
    check("gradien berlapis", pixel(265, 40) == 0x102030 && pixel(295, 40) == 0xD04020);
    check("gradien ke transparent", pixel(340, 40) == 0xFFFFFF);
    check("gulir", current->ey > 1700);
    view_scroll(current, 0, 60);
    pump(30, NULL);
    check("tetap di tempat saat digulir", pixel(page.w - 10, 10) == 0xC03060 && pixel(50, 40) == 0xE0A020);
    view_scroll(current, 0, 0);
    click(60, 158);
    check("klik", pump(5000, alerted) && !strcmp(last_alert, "ditekan"));
    pump(60, NULL);
    check("kelas mengganti variabel", pixel(30, 30) == 0x102030);

    /* find in the page, zoom */
    browser_window_search(current->bw, NULL, SEARCH_FLAG_FORWARDS | SEARCH_FLAG_SHOWALL, "kenanga");
    pump(30, NULL);
    check("cari di halaman", current->sy > 0);
    browser_window_search_clear(current->bw);
    view_scroll(current, 0, 0);
    view_zoom(current, 2);
    pump(60, NULL);
    check("perbesaran", pixel(60, 60) == 0x102030 && pixel(250, 90) == 0x102030);
    view_zoom(current, 1);
    pump(60, NULL);

    /* a form, typed into */
    click(60, 205);
    type("halo dunia");
    ui_event(&(struct event){ .kind = EV_KEY, .key = '\r' });
    check("formulir", pump(10000, searched) && strstr(asked, "q=halo+dunia") && strstr(asked, "h=1+2"));
    check("judul hasil", titled("Hasil"));

    /* back and forward, cookies, redirects, a page that is not there */
    check("bisa mundur", browser_window_back_available(current->bw));
    current->loading = true;
    browser_window_history_back(current->bw, false);
    check("mundur", pump(20000, judged) && !strncmp(current->title, "beres", 5));
    current->loading = true;
    browser_window_history_forward(current->bw, false);
    check("maju", pump(10000, loaded) && titled("Hasil"));
    check("cookie kembali ke situs", go(HOST "/kue") && titled("SRJ"));
    check("pengalihan", go(HOST "/alih") && titled("Tujuan") && current->url && strstr(current->url, "/tujuan"));
    check("404", go(HOST "/entah") && titled("Tidak ada"));

    /* the window gets narrower and wide again: @media */
    int w = win.w, h = win.h;
    bool wide = go(HOST "/lebar") && pixel(9, 90) == 0x208040;
    ui_event(&(struct event){ .kind = EV_RESIZE, .x = 480, .y = h });
    pump(300, NULL);
    bool narrow = pixel(9, 90) == 0xC03060;
    ui_event(&(struct event){ .kind = EV_RESIZE, .x = w, .y = h });
    pump(300, NULL);
    check("@media mengikuti jendela", wide && narrow && pixel(9, 90) == 0x208040);

    events();
    if (go(HOST "/dalam/taut")) click(50, 20);
    pump(100, NULL);
    check("tautan di dalam judul, base dari puncak", titled("x /tujuan / /jauh/sekali"));
    click(85, 20);
    pump(100, NULL);
    check("huruf tebal di dalam tautan", titled("y /tujuan / /jauh/sekali"));

    view_go(current, HOST "/komponen");
    check("halaman komponen", pump(20000, judged));
    check(current->title ? current->title : "judul", current->title && !strncmp(current->title, "beres", 5));

    /* a file */
    view_go(current, HOST "/berkas.bin");
    bool whole = pump(20000, kept) && loads->state == 1 && loads->got == FILE_SIZE;
    FILE *f = whole ? fopen(loads->path, "rb") : NULL;
    for (int i = 0, c; whole && f && i < FILE_SIZE; i++) if ((c = getc(f)) != (uint8_t)(i * 7 + (i >> 8))) whole = false;
    if (f) fclose(f); else whole = false;
    check("unduhan", whole);
    if (loads) remove(loads->path);

    /* pages of our own; a site gets at none of it */
    static const char *const own[] = { "awal", "markah", "riwayat", "unduhan", "setelan", "tentang", "konsol" };
    for (int i = 0; i < 7; i++) {
        char a[40];
        snprintf(a, sizeof a, "bz://%s/", own[i]);
        check(own[i], go(a) && current->ey > 100 && current->title && strcmp(current->title, "Tidak ada"));
    }

    /* tabs */
    struct gui_window *first = current, *second = view_open(HOST "/tujuan", true);
    check("tab kedua", second && current == second && second != first);
    check("tab kedua memuat", pump(10000, loaded));
    view_close(second);
    pump(20, NULL);
    check("tab ditutup", current == first && !quitting);

    if (bad) printf("PERAMBAN: %d dari %d pemeriksaan gagal\n", bad, checks);
    else printf("MILESTONE: PERAMBAN OK (%d checks: HTML, CSS, JavaScript, forms, cookies, downloads, tabs; %d requests, %lld ms)\n", checks, served, (long long)(now_ms() - began));
    fflush(NULL);
    _Exit(bad ? 1 : 0);
}
