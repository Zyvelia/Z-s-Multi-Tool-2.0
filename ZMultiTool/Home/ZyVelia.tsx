import React,{useState,useRef,useEffect} from 'react'
import {X,Headphones,HeartCrack,Moon,Lock,Heart} from 'lucide-react'
import {Scene} from './Scenes'
const titles=['Paradise Lost','Vibes Only','Stay Low','Poke!']
const captions=['The future is mine.','Just me and my playlist.','Even ghosts need sleep.','You found me. Now behave.']
const hints=['','Listen closely to the lettering.','Look for the moon below the tools.','A broken heart hides in the sidebar.']
export function Intro({dismiss}:{dismiss:()=>void}){
 useEffect(()=>{const timer=setTimeout(dismiss,2100)
 const skip=(e:KeyboardEvent)=>{if(['Escape','Enter',' '].includes(e.key)){e.preventDefault();dismiss()}}
 window.addEventListener('keydown',skip)
 return()=>{clearTimeout(timer);window.removeEventListener('keydown',skip)}},[])
 return <div className="intro" onClick={dismiss}><Scene index={0}/><div className="splashText"><div className="micro">✦　 ZYVELIA　 /　 PARADISE LOST</div><b>ZMT<span>.</span></b><div className="strap">MULTI TOOL</div><div className="streak"/><em>The future is mine.</em></div><button onClick={dismiss}>Skip intro　→</button></div>
}
export function useAlbum(host:any){
 const [found,save]=useState(()=>{try{return host?1:(Number(localStorage.getItem('zmt.album'))&15)|1}catch{return 1}})
 const [page,select]=useState(0)
 const ref=useRef<HTMLDialogElement>(null)
 function reveal(n:number){
   const next=found|(1<<n)
   select(n);save(next)
   if(host)host.postMessage('album:'+n)
   else try{localStorage.setItem('zmt.album',String(next))}catch{}
   ref.current?.showModal()
 }
 function clue(n:number){
   const Icon=[Heart,Headphones,Moon,HeartCrack][n]
   return <button className={'clue clue'+n} aria-label={['ZyVelia gallery','Headphones','Moon','Broken heart'][n]} onClick={()=>reveal(n)}><Icon/></button>
 }
 const dialog=<dialog ref={ref} className="album" aria-label="ZyVelia gallery" onClick={e=>{if(e.target===ref.current)ref.current.close()}}>
 <div className="albumBody"><div className="albumBar"><span>ZYVELIA　 /　 {Array.from(found.toString(2)).filter(c=>c==='1').length} OF 4</span><button aria-label="Close gallery" onClick={()=>ref.current?.close()}><X/></button></div>
 <div className={'sprite pic'+page} key={page} role="img" aria-label={titles[page]}/>
 <h2>{titles[page]}</h2><p>{captions[page]}</p>
 <div className="shelf">{titles.map((t,n)=><button key={n} aria-label={found&(1<<n)?t:hints[n]} aria-pressed={page===n} className={found&(1<<n)?'sprite pic'+n:''} onClick={()=>{if(found&(1<<n))select(n)}} title={found&(1<<n)?t:hints[n]}>{!(found&(1<<n))&&<Lock/>}</button>)}</div></div></dialog>
 return {dialog,clue,save,reveal}
}
