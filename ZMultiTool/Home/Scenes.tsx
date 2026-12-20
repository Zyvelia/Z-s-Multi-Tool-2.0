import React from 'react'
import {Activity,Shield,Music,Gamepad2,Layers,Terminal,Boxes} from 'lucide-react'
export const names=['Nightfall','Orbit','Spectrum','Ribbon']
export function Scene({index}:{index:number}){
 if(index===0)return <Night/>;index--
 return <div className={'scene scene'+index} key={index} aria-hidden>
 {index===2?<div className="art"/>:<><div className="stars"/><div className="aurora"/>
 {index===0?<div className="orbit">
 {[1,2,3].map(i=><div key={i} className={'ring ring'+i}><i/></div>)}
 <div className="stack">{[2,1,0].map(i=><div key={i} style={{top:i*26}}>{!i&&<Boxes strokeWidth={1.25}/>}</div>)}</div>
 {[Activity,Shield,Gamepad2,Music,Terminal,Layers].map((G,i)=><div key={i} className="sat" style={{left:(50+40*Math.cos(i*Math.PI/3-.36))+'%',top:(50+36*Math.sin(i*Math.PI/3-.36))+'%',animationDelay:-i*.8+'s'}}><G/></div>)}
 </div>:<svg className="spectrum" viewBox="0 0 900 600" preserveAspectRatio="none">
 <defs><linearGradient id="s"><stop stopColor="#7768ff" stopOpacity="0"/><stop offset=".46" stopColor="#ff70c9"/><stop offset=".74" stopColor="#a689ff"/><stop offset="1" stopColor="#56ffff"/></linearGradient></defs>
 {Array.from({length:58},(_,i)=><path key={i} stroke="url(#s)" strokeWidth={i%9===0?2:.8} fill="none" opacity=".67" d={'M0 '+(330+i*4)+' C440 '+(590-i*6)+' 440 '+(45+i*8)+' 615 '+(156+i*3)+' S780 '+(450-i*8)+' 1000 '+(130+i*5)}/>)}
 </svg>}</>}
 </div>
}
function Night(){return <div aria-hidden className="night">
<div className="portrait"><svg viewBox="0 0 1254 1254">
<defs><radialGradient id="glint"><stop stopColor="#ff188d" stopOpacity=".8"/><stop offset="1" stopColor="#fb007b" stopOpacity="0"/></radialGradient>
<linearGradient id="lid" x2="0" y2="1"><stop stopColor="#130913"/><stop offset="1" stopColor="#70394e"/></linearGradient></defs>
<g className="glint" fill="url(#glint)"><ellipse cx="606" cy="459" rx="83" ry="41" transform="rotate(-24 606 459)"/><circle cx="441" cy="535" r="35"/><circle cx="754" cy="222" r="46"/></g>
<g transform="translate(598 458) rotate(-25)"><g className="blink"><path fill="url(#lid)" d="M-56 5Q-12 -42 54 -5Q18 31 -56 5"/><path d="M-56 5Q18 31 54 -5" stroke="#0b040c" strokeWidth="8" fill="none"/></g></g>
<g transform="translate(439 535) rotate(-31)"><path className="blink" fill="#321424" d="M-19 -10H20V10Q0 24 -19 8Z"/></g>
<g fill="none" strokeLinecap="round"><g className="strand"><path stroke="#160916" strokeWidth="4" d="M558 103Q492 251 661 481T652 760M399 222Q351 439 513 636"/><path stroke="#d32371" opacity=".5" d="M553 104Q492 251 659 481T649 760"/></g>
<g className="strand back"><path stroke="#ff2890" strokeWidth="2" d="M931 97C1089 171 1017 445 1184 477M954 126Q1048 215 1083 466T1242 727"/><path stroke="#130915" strokeWidth="6" d="M932 94C1081 176 1008 443 1184 479"/></g></g></svg></div>
{Array.from({length:35},(_,i)=><i key={i} style={{left:45+(i*17%55)+'%',animationDelay:-i*.83+'s',animationDuration:6+i%7+'s'}}/>)}</div>}
