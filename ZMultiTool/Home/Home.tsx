import {Intro,useAlbum} from './ZyVelia'
import {Scene,names} from './Scenes'
import React,{useEffect,useState} from 'react'
import {createRoot} from 'react-dom/client'
import {Heart,HeartCrack,Smartphone,SlidersHorizontal,Palette,Package,Orbit,Settings,Layers,LayoutGrid,Store,ArrowUpRight,Gamepad2,Activity,Music,Shield,Notebook,Box,Search,X,Command,PanelLeft,Monitor,MessageCircle} from 'lucide-react'
type Tool={id:string,name:string,category:string}
const host=(window as any).chrome?.webview
const sample=['Gaming Hub','Media Center','System Monitor','Secure Vault','Notes','AI Chat'].map((name,i)=>({id:String(i),name,category:['Gaming','Media','System','Security','Productivity','AI'][i]}))
function icon(name:string){
 return [/gam/i,/media|music/i,/monitor/i,/vault/i,/note/i,/chat/i,/system/i].map((r,i)=>r.test(name)?[Gamepad2,Music,Activity,Shield,Notebook,MessageCircle,Monitor][i]:null).find(Boolean)||Box
}
function Home(){
 const [intro,start]=useState(true)
 const album=useAlbum(host)
 const [tools,set]=useState<Tool[]>(host?[]:sample),[open,show]=useState(false),[q,query]=useState(''),[toast,say]=useState('')
 const [scene,choose]=useState(0),[busy,loading]=useState('')
 function switchScene(){const n=(scene+1)%names.length;choose(n);if(host)host.postMessage('scene:'+n)}
 function launch(t:Tool){
   if(busy)return
   loading(t.name)
   requestAnimationFrame(()=>requestAnimationFrame(()=>{action('open:'+t.id);if(!host)setTimeout(()=>loading(''),900)}))
 }
 const action=(id:string)=>host?host.postMessage(id):say('Preview · '+(tools.find(t=>'open:'+t.id===id)?.name||id))
 useEffect(()=>{
 const receive=(e:any)=>{
   if(e.data?.album){album.save(e.data.album);return}
   if(Array.isArray(e.data))set(e.data)
   else if(e.data==='done'){loading('')}
   else if(Number.isInteger(e.data))choose(e.data)
 }
 host?.addEventListener('message',receive)
 host?.postMessage('ready')
 window.onkeydown=e=>{if(document.querySelector('dialog[open],.intro'))return;if(e.key==='Escape')query('');if(e.ctrlKey&&e.key==='k'){e.preventDefault();document.querySelector('input')?.focus()}}
 return ()=>host?.removeEventListener('message',receive)
 },[])
 useEffect(()=>{if(toast){let timer=setTimeout(()=>say(''),1800);return()=>clearTimeout(timer)}},[toast])
 const builtins=[['Marketplace','Discover tools',Store],['Installed','Manage modules',Package],['Live Server','Mobile link',Smartphone],['Activity','Task center',Activity],['Workspace','Workspace',PanelLeft],['Settings','Settings',Settings]] as const
 const [demoFav,mark]=useState(['0','2'])
 const favorites=tools.filter(t=>host?(t as any).favorite:demoFav.includes(t.id))
 function favorite(t:Tool){if(host)action('fav:'+t.id);else mark(demoFav.includes(t.id)?demoFav.filter(x=>x!==t.id):[...demoFav,t.id])}
 const match=(name:string)=>name.toLowerCase().includes(q.trim().toLowerCase())
 const filtered=(open?favorites:tools).filter(t=>match(t.name+' '+t.category))
 function tile(t:Tool){const G=icon(t.name),liked=favorites.includes(t)
 return <div className="card" key={t.id}><button className="tile" onClick={()=>launch(t)}><span className="ico"><G/></span><span>{t.name}<small>{t.category}</small></span></button><button className="fav" aria-label={'Favorite '+t.name} aria-pressed={liked} onClick={()=>favorite(t)}><Heart fill={liked?'currentColor':'none'}/></button></div>}
 return <>{intro&&<Intro dismiss={()=>start(false)}/>}<div className="ambient">{scene!==0&&<Scene index={scene}/>}</div><main style={intro?{visibility:'hidden'}:undefined}>
 <nav><svg viewBox="0 0 80 80" className="mark" aria-label="ZMT"><path fill="currentColor" d="M2 20L76 2 60 12 72 8 23 60 78 39 64 50 80 45 5 77 15 68 1 74 45 24 9 32 16 27Z"/><path stroke="currentColor" d="M1 16L69 1M2 79L76 49M22 44L51 18"/></svg>
 <button className="active" aria-label="All tools" title="All tools" onClick={()=>{show(false);query('')}}><LayoutGrid/></button>
 {album.clue(3)}{builtins.map(([id,label,G])=><button key={id} title={label} aria-label={label} onClick={()=>action(id)}><G/></button>)}
 </nav>
 <section><header><strong>ZMT<span>.</span></strong><div className="rule"/><span className="tag">MULTI TOOL</span>{album.clue(1)}<button title="Change scene" className="sceneBtn" onClick={switchScene}><Palette/>{names[scene]}</button><button className="identity" onClick={()=>album.reveal(0)}><span className="sprite pic0"/><span>ZyVelia<small>PARADISE LOST</small></span></button></header>
 <div className="content"><div className="heading"><h1>My tools</h1><span className="count">{String(tools.length).padStart(2,'0')}</span></div>
 <label><Search/><input placeholder="Search tools and categories" value={q} onChange={e=>query(e.target.value)} onKeyDown={e=>{if(e.key==='Enter'&&filtered.length===1)launch(filtered[0])}}/>{q?<button aria-label="Clear" onClick={()=>query('')}><X/></button>:<kbd>Ctrl K</kbd>}</label>
 <div className="tabs"><button className={!open?'selected':''} onClick={()=>show(false)}><LayoutGrid/>All tools</button><button className={open?'selected':''} onClick={()=>show(true)}><Heart/>Favorites</button><button onClick={()=>action('Installed')}><SlidersHorizontal/>Manage</button></div>
 <div className="scroll" key={String(open)}><div className="grid">{filtered.map(tile)}
 {!open&&builtins.filter(([id,label])=>match(id+' '+label)).map(([id,label,G])=><button key={id} className="tile builtin" onClick={()=>action(id)}><span className="ico"><G/></span><span>{label}<small>ZMT</small></span><ArrowUpRight/></button>)}
 <p>{q?'No matching tools':open?'Tap a heart to pin a tool here.':'No tools yet'}</p></div></div></div>
 <footer><button className="primary" onClick={()=>action('Marketplace')}><Store/>Marketplace<ArrowUpRight/></button><button onClick={()=>action('Workspace')}><PanelLeft/>Workspace</button><div className="seal">{album.clue(2)}<span>TRUST NO ONE</span><div/></div></footer>
 </section></main>
 {album.dialog}{busy&&<aside className="loader" role="status"><Layers/><b>Opening {busy}…</b><progress/></aside>}{toast&&<output>{toast}</output>}</>
}
createRoot(document.getElementById('root')!).render(<Home/>)
