// GAME ENGINE: game logic only - no drawing, no page, no sound. Runs identically in the browser, in Node and (later) on the server.
function resetEnt(e){Object.assign(e,{vx:0,vz:0,y:0,fall:0,k:0,route:[],ri:0,rEnd:'cont',blk:null,eng:null,engT:0,shed:0,stun:0,tcd:0,imm:0,mcd:0,down:false,carry:false,act:0,actT:0,actDur:0,dv:null,catchMode:'',hs:false,fallR:0,roll:0,link:null,reach:false,pile:null,downT:0,getUp:0});}

function applyFat(e){const f=e.fat==null?1:e.fat;if(e.spd0){e.spd=e.spd0*(0.9+0.1*f);e.str=e.str0*(0.95+0.05*f);e.agi=e.agi0*(0.93+0.07*f);}}

function moveToward(e,tx,tz,sp,dt,acc=7){e.tg=e.tg||{};e.tg.x=tx;e.tg.z=tz;e.tg.sp=sp;
 let dx=tx-e.x,dz=tz-e.z;const m=Math.hypot(dx,dz);
 let vx=0,vz=0;if(m>0.05){const s=Math.min(sp,m*4);vx=dx/m*s;vz=dz/m*s;}
 drive(e,vx,vz,dt,acc);
}

function bodyCaps(e){const c=e.cap||(e.cap={});c.top=Attr.move.topSpeed(e);c.accel=Attr.move.accel(e);c.decel=Attr.move.decel(e);c.turnLow=Attr.move.turnRate(e,0);c.cutKeep=Attr.move.cutKeep(e,PI/2);
 c.pedal=Attr.move.backpedal(e);c.lateral=Attr.move.lateral(e);c.hipT=lerp(0.34,0.12,clamp((Attr.eff(e,'AGI')-50)/49,0,1));return c;}

function drive(e,vx,vz,dt,acc=7){
 const contact=G.phase!=='live'||window.__oldPhys||e.side==='ref'||e.eng||e.link||e.pile||e.down||isAct(e,'tackle')||isAct(e,'dive')||isAct(e,'juke')||isAct(e,'spin')||isAct(e,'stiff')||isAct(e,'truck')||isAct(e,'kneel');
 e.freeStep=!contact;
 if(contact){acc*=e.accM||1;let bl=Math.min(1,dt*acc);const cs=Math.hypot(e.vx,e.vz),ns=Math.hypot(vx,vz);if(cs>3.5&&ns>0.1)bl=Physics.cutBlend((e.vx*vx+e.vz*vz)/(cs*ns),cs,e.agi||65,bl);e.vx+=(vx-e.vx)*bl;e.vz+=(vz-e.vz)*bl;return;}
 const c=e.cap||bodyCaps(e);const tk=e.tbOn?feelTop(e):1;if(tk>1){vx*=tk;vz*=tk;}let ws=Math.hypot(vx,vz);
 // backpedal / shuffle: a coverage defender facing the QB is slower moving backward or sideways until he opens his hips
 if(e.pedal&&!e.hipsOpen&&ws>0.3){const q=OFF.QB,fa=Math.atan2(q.x-e.x,q.z-e.z),cs=Math.cos(Physics.wrapA(Math.atan2(vx,vz)-fa));e.faceAt=fa;
  const lim=cs<-0.34?c.pedal:cs<0.34?c.lateral:1;if(lim<1&&ws>c.top*lim*1.04){e.hipT=(e.hipT||0)+dt;if(e.hipT>=c.hipT){e.hipsOpen=true;e.faceAt=null;}else{const k=c.top*lim/ws;vx*=k;vz*=k;ws=c.top*lim;}}
  else if(lim<1){e.hipT=0;}}
 else e.faceAt=null;
 const s=Math.hypot(e.vx,e.vz),top=Math.max(c.top*(e.carry?0.97:1),ws);
 const fa=e.tbOn||e.brk?feelAcc(e):1;
 const n=Physics.steer(e.vx,e.vz,vx,vz,{top:top*(tk>1?tk:1),accel:c.accel*fa,decel:c.decel,turn:c.turnLow*(1-0.55*Math.min(1,s/c.top)),cutKeep:c.cutKeep},dt);
 e.vx=n.vx;e.vz=n.vz;e.cutNow=n.cut;
}

function separate(){
 for(let i=0;i<PLAYERS.length;i++)for(let j=i+1;j<PLAYERS.length;j++){const a=PLAYERS[i],b=PLAYERS[j];if(a.eng===b||a.down||b.down||(a.link&&a.link.t===b)||(b.link&&b.link.t===a))continue;
  if(G.phase!=='live'||window.__oldPhys){const dx=b.x-a.x,dz=b.z-a.z,m=Math.hypot(dx,dz);if(m>0&&m<0.75){const p=(0.75-m)/2;a.x-=dx/m*p;a.z-=dz/m*p;b.x+=dx/m*p;b.z+=dz/m*p;}continue;}
  const c=Physics.collide(a,b);if(!c)continue;if(a.side===b.side){c.avx*=0.15;c.avz*=0.15;c.bvx*=0.15;c.bvz*=0.15;} /* teammates brush past each other; opponents trade full momentum */if(Math.abs(c.avx)+Math.abs(c.avz)>0.05)a.bump=G.playT;if(Math.abs(c.bvx)+Math.abs(c.bvz)>0.05)b.bump=G.playT;a.x+=c.ax;a.z+=c.az;b.x+=c.bx;b.z+=c.bz;a.vx+=c.avx;a.vz+=c.avz;b.vx+=c.bvx;b.vz+=c.bvz;}
}

function integrate(dt){
 for(const e of ALL){
  if(e.actDur>0){e.actT+=dt;if(e.actT>=e.actDur)actEnd(e);}else e.actT+=dt;
  if(e.mcd>0)e.mcd-=dt;if(e.imm>0)e.imm-=dt;if(e.tcd>0)e.tcd-=dt;
  e.x+=e.vx*dt;e.z+=e.vz*dt;e.x=clamp(e.x,-HALF_W-6,HALF_W+6);e.z=clamp(e.z,-54,114);if(e.side==='off'&&G.phase==='live')histPush(e);
  const sp=Math.hypot(e.vx,e.vz);if(G.phase==='live')e.runD=(e.runD||0)+sp*dt;e.k+=(Math.min(1,sp/4.2)-e.k)*Math.min(1,dt*8);if(e.down)e.k=0;e.phase+=dt*sp*1.9;
  if(e.faceAt!=null&&!e.down)e.face=angLerp(e.face,e.faceAt,dt*9);
  else if(sp>0.45&&!e.down&&!isAct(e,'dive')&&!isAct(e,'tackle')&&!isAct(e,'juke'))e.face=angLerp(e.face,Math.atan2(e.vx,e.vz),dt*9);
  if(e.shove){const k=Math.min(dt,e.shove.t);e.x+=e.shove.vx*k;e.z+=e.shove.vz*k;e.shove.t-=dt;if(e.shove.t<=0)e.shove=null;}
  if(e.pile){e.vx=e.pile.x;e.vz=e.pile.z;e.pile.x*=0.9;e.pile.z*=0.9;if(Math.hypot(e.pile.x,e.pile.z)<0.2)e.pile=null;}
  if(e.downT>0)e.downT-=dt;
  const fallen=e.down&&e.downT<=0,tgt=fallen?(e.fallDir||1)*1.45:0,tr=fallen?(e.fallR||0)*1.45:0,fr=fallen?6:4;
  e.fall=lerp(e.fall,tgt,Math.min(1,dt*fr));e.roll=lerp(e.roll||0,tr,Math.min(1,dt*fr));
 }
}

function glue(e,dt){
 if(!e.link)return;const t=e.link.t,tx=t.x+e.link.ox,tz=t.z+e.link.oz,k=Math.min(1,dt*14);
 const gx=(tx-e.x)*k,gz=(tz-e.z)*k,gm=Math.hypot(gx,gz),cap=9*dt;const f=gm>cap?cap/gm:1;e.x+=gx*f;e.z+=gz*f;e.vx=t.vx;e.vz=t.vz;
}
