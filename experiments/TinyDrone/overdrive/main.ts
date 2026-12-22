import {vessel as v, controls as c, autopilot as ap, ui, time, wait, terminal, computers} from "ksl";

const clamp=(x:number,lo:number,hi:number)=>Math.min(hi,Math.max(lo,x));
const rad=Math.PI/180, meters=600000*rad;
const east=()=>(v.longitude+74.5576754)*meters;
const north=()=>(v.latitude+.09720777)*meters;
// Quintic B-spline in a local frame relative to the KSC pad. East and
// north in metres, height above sea level. Clamped at both ends.
const knots=[0,0,0,0,0,0,1.493,3.731,7.463,10.448,11.94,12.986,14.352,15.391,16.322,17.459,18.452,19.443,20.073,20.675,21.577,22.454,23.485,24.361,25.12,25.81,26.88,27.95,29.21,30.64,31.588,32.343,33.1,33.856,34.792,35.353,35.914,36.654,37.467,38.509,39.661,41.461,43.061,44.361,45.431,45.431,45.431,45.431,45.431,45.431];
const points=[[0,0,99],
  [0,0,99],
  [0,0,99],
  [-0.05609,1.73642,100.27393],
  [-48.7511,-32.33529,90.01122],
  [-166.4368,-220.97755,80.73708],
  [-381.73001,-225.12774,67.54862],
  [-355.18061,-381.08666,73.34323],
  [-472.70019,-319.15037,71.13625],
  [-438.86691,-256.83248,70.53105],
  [-545.07406,-258.32096,73.34707],
  [-595.01596,-239.57343,69.67956],
  [-629.47314,-126.90779,72.17685],
  [-715.61024,-108.10538,70.39676],
  [-782.11514,-71.70294,72.18779],
  [-834.52219,-77.20431,72.28148],
  [-883.56753,-80.71134,71.11589],
  [-956.37235,-74.20495,75.41359],
  [-994.73901,-99.74693,70.44981],
  [-994.54609,-132.22405,75.39866],
  [-977.27105,-188.0682,70.22866],
  [-952.90721,-185.09792,70.95484],
  [-927.30467,-183.38028,70.28293],
  [-904.53197,-157.81394,71.27773],
  [-863.58165,-143.49905,75.45817],
  [-865.36733,-121.72679,71.86357],
  [-866.64344,-34.35636,70.67628],
  [-879.95417,-16.29806,72.75999],
  [-954.71864,-18.48269,71.25254],
  [-973.93128,-53.7972,72.83844],
  [-948.2476,-89.67739,70.88483],
  [-899.5245,-79.04137,72.84645],
  [-842.8739,-86.75817,71.28949],
  [-769.29753,-73.76787,72.83359],
  [-734.19682,-106.70174,72.0377],
  [-682.57194,-155.10854,71.76444],
  [-600.96442,-142.11349,72.70154],
  [-552.52365,-136.22243,71.98461],
  [-342.84768,-80.51971,74.73949],
  [-134.09468,-35.48722,82.2009],
  [-13.72582,-1.02203,79.77037],
  [0,0,77.3],
  [0,0,77.3],
  [0,0,77.3]];
const finish=knots[knots.length-1];
function track(t:number){
    t=clamp(t,0,finish);
    let i=5;
    while(i<points.length-1 && knots[i+1]<t)i++;
    const work=points.slice(i-5,i+1).map(p=>p.slice());
    for(let d=1;d<=5;d++){
        for(let j=5;j>=d;j--){
            const k=i+j-5;
            const f=(t-knots[k])/(knots[k+6-d]-knots[k]);
            for(let a=0;a<3;a++)work[j][a]+= (1-f)*(work[j-1][a]-work[j][a]);
        }
    }
    return work[5];
}
function state(t:number){
    const p=track(t),lo=track(t-.08),hi=track(t+.08);
    return {p,vel:p.map((x,i)=>(hi[i]-lo[i])/.16),
         acc:p.map((x,i)=>(hi[i]+lo[i]-2*x)/.0064)};
}
function leg(t:number){
    return t<16.322?"Dishes":t<19.443?"South":t<20.675?"Tunnel-W":
        t<25.12?"Hairpin":t<27.95?"Skybridge":t<30.64?"Chicane":t<33.856?"Lab":
        t<35.914?"Tunnel-E":t<39.661?"Bypass":t<41.461?"Dash":t<finish?"Brake":"Pad";
}
export async function main(){
    if(!v.active || !v.landed || v.body!=="Kerbin" || Math.hypot(east(),north())>3 ||
       Math.abs(v.mass-9.41)>.15 || v.liquidFuel<376){
        terminal.print("Start the 9.41 t Tiny Drone - Overdrive on the KSC launchpad.");return;
    }
    let phase="Ready",peak=0,lap=0;
    function sample(){
        peak=Math.max(peak,v.surfaceSpeed);
        lap=time.seconds-start;
    }
    ui.metric("OVERDRIVE",()=>phase,"accent");
    ui.section("TINY DRONE    /    KSC");
    ui.metric("Speed",()=>Math.round(v.surfaceSpeed*3.6)+" km/h");
    ui.metric("Peak",()=>Math.round(peak*3.6)+" km/h");
    ui.metric("Clock",()=>lap.toFixed(2)+" s");
    ui.metric("Height ASL",()=>v.altitude.toFixed(1)+" m");
    ui.metric("Clearance",()=>v.clearance.toFixed(1)+" m");
    ui.metric("Throttle",()=>Math.round((c.throttle||0)*100)+" %","info");
    ui.metric("Mach",()=>v.aero.mach.toFixed(2));
    ui.metric("Fuel",()=>Math.round(v.liquidFuel/3.78)+" %");
    ui.metric("Pad",()=>Math.hypot(east(),north()).toFixed(1)+" m");
    c.chaseCamera=true; c.sas=false;c.rcs=false;c.throttle=0;
    ap.holdHeading(270,90);
    terminal.print("KSC obstacle course. Stop before ignition to cancel.");
    await wait.seconds(.6);
    if(!v.active||!v.landed)return;
    c.throttle=.21; v.stage();phase="Launch";
    const start=time.seconds;
    await wait.seconds(.16);
    // Boost southwest and tumble against the velocity vector. Integrating
    // nose movement avoids the heading discontinuity at vertical pitch.
    async function sprint(){
        const r=computers.list()[0];
        const forward= .765*r.rightEast+.644*r.rightNorth;
        const side=.765*r.rightNorth-.644*r.rightEast;
        const norm=Math.max(Math.abs(forward),Math.abs(side));
        ap.holdHeading(230,.3);
        phase="Sprint";
        while(v.nose.up>.31 && time.seconds-start<3){
            c.throttle=clamp(.12/Math.max(.3,v.nose.up),0,1);
            sample(); await wait.tick();
        }
        c.throttle=1;
        while(v.surfaceSpeed<117 && time.seconds-start<4){sample(); await wait.tick();}
        c.throttle=0;
        phase="Backflip";
        let angle=0,prior=v.nose,s=time.seconds;

        while(time.seconds-s<4.6){
            const n=v.nose;
            const step=Math.acos(clamp(n.east*prior.east+n.north*prior.north+n.up*prior.up,-1,1));
            angle+=step;prior=n;
            if(angle>7.56 || (angle>4.8 && step/time.delta<.2) || (v.altitude<71 && v.verticalSpeed<-1))break;
            // Feed gimbal torque while adding speed. Brake on the opposite side of the flip.
            c.throttle=(angle<.42 || (angle>2.26 && angle<4.49 && v.surfaceSpeed>111))?1:0;
            const sign=angle<3.86?1:-1;
            c.pitch=side*sign/norm;c.yaw=forward*sign/norm;c.roll=0;
            sample(); await wait.tick();
        }

        c.throttle=0;
        ap.holdHeading(50,34);
        phase="Arrest";
        while(v.verticalSpeed< -3 && time.seconds-s<6 && !v.landed){
            c.throttle=v.nose.up>.46?1:0;
            sample(); await wait.tick();
        }
    }
    // Convert the last part of the turn into a ballistic pass. The nozzle
    // needs to face west on exit to shed eastward speed before the lab wall.
    async function bridge(){
        const r=computers.list()[0];
        const yaw=clamp(Math.tan(.50-Math.asin(clamp(r.rightEast,-.48,.64))),-.9,1),pitch=r.rightNorth>0?-1:1;
        phase="Flick";
        let angle=0,prev=v.nose;
        const s=time.seconds;
        let launched=false;

        while(time.seconds-s<4){
            const n=v.nose;
            const step=Math.acos(clamp(n.east*prev.east+n.north*prev.north+n.up*prev.up,-1,1));
            angle+=step;prev=n;
            if(!launched){
                const remain=10.86-v.verticalSpeed;
                c.throttle=clamp((remain/time.delta+v.gravity)*v.mass/(v.availableThrust*Math.max(.46,n.up)),0,1);
                if(remain<.12)launched=true;
            }else{phase="Inverted";c.throttle=0;}
            const sign=angle<(r.rightEast>.82?3.4:3.42)?1:-1;
            c.pitch=pitch*sign;c.yaw=yaw*sign;c.roll=0;
            if((angle>6.6 && n.east<-.53) || angle>6.94 || (angle>4.2 && step/time.delta<.25))break;
            sample(); await wait.tick();
        }
        phase="Catch";

        ap.holdHeading(328,40);
        const exitSpeed=clamp(10-.95*(east()+867),6,11);
        while(v.eastSpeed>exitSpeed && v.verticalSpeed<7.2 && time.seconds-s<3.22 && !v.landed){
            c.throttle=v.nose.east<-.5?clamp((v.eastSpeed-2)*v.mass/(.038*v.availableThrust*(-v.nose.east)),0,1):0;
            sample(); await wait.tick();
        }
    }
    // Buy clearance before turning. Estimate the deceleration still needed
    // from closing speed, remaining east-west distance and aerodynamic drag.
    async function brake(){
        phase="Boost";
        const s=time.seconds;
        // The pitch-over and braking burn scrub the last 15 m of cross range.
        // Reproject the intercept each tick instead of holding a single azimuth.
        while(v.eastSpeed<183 && time.seconds-s<.88 && v.verticalSpeed<13.5){
            // Allow for the impulse delivered while the nose slews to the next heading.
            const lead=Math.min(.29*v.availableThrust/v.mass,183-v.eastSpeed);
            const along=Math.max(30,v.eastSpeed+lead*v.nose.east);
            const miss=north()-east()*(v.northSpeed+lead*v.nose.north)/along-15;
            const heading=81.5+clamp(.16*miss,-9,9);
            ap.holdHeading(heading,3.15);
            c.throttle=1;sample();await wait.tick();
        }
        c.throttle=0;
        phase="Brake";
        while(time.seconds-s<5 && !v.landed && v.eastSpeed>2.9 && east()<.85){
            const f=v.nose,ve=v.eastSpeed,vn=v.northSpeed,dx=Math.max(.65,-east());
            const a=ve<29?clamp((ve-1)/.084,8,95):clamp(ve*ve/(2*Math.max(dx-.026*ve,1))-.00042*ve*ve,10,128);
            const correction=clamp((vn+north()*ve/dx)/Math.max(ve,35),-.4,.4);
            const hdg=f.east>-.86?263:(dx>107?256:256.2-11*correction);
            const g=clamp(9.8+1.5*(78-v.altitude)-3.1*v.verticalSpeed,2,32);
            const angle=clamp(Math.atan2(g,a)/rad,8,56);
            ap.holdHeading(hdg,ve<33?83:f.east>-.78?76:(time.seconds-s<2.37?74:angle));
            c.throttle=f.east<-.73 && f.up>-.12 && (a>45 || dx<75) ?clamp(a*v.mass/(-f.east*v.availableThrust),0,1):0;
            sample(); await wait.tick();
        }
        // Cut the lateral burn while the nose rotates back toward vertical.
        ap.holdHeading(0,90);
        while(v.nose.up<.74 && v.verticalSpeed>-4 && !v.landed && time.seconds-s<5.5){
            c.throttle=0;sample();await wait.tick();
        }
    }
    await sprint();
    let passed=false,braked=false,shot=false;
    // Enter the spline at race speed. The initial knots shape the first bend.
    let zero=time.seconds-10.12;
    let zGoal=track(finish)[2],descent=false;
    for(;;){
        const t=time.seconds-zero,dt=time.delta;
        if((t>1 && v.landed)||v.availableThrust<100||!v.active)break;
        if(!shot && east()< -849){shot=true;zero-=.52;continue;}
        if(!passed && t>=25.660){passed=true; await bridge();zero-=.54;continue;}
        if(!braked && t>39.311 && east()>-551){braked=true;await brake();zero=time.seconds-finish;continue;}
        phase=leg(t);

        // The measured thrust axis trails a steering command by about 0.73 s.
        const now=state(t),next=state(t+.73);
        const x=east(),y=north();
        if(t>=finish){
            if(!descent && Math.hypot(x+1.2*v.eastSpeed,y+1.2*v.northSpeed)<4.4 && Math.hypot(v.eastSpeed,v.northSpeed)<2.5 && v.nose.up>.94)descent=true;
            if(descent){
                const sink=clamp((zGoal-74.4)*1.95,1.36,5.5);
                zGoal-=dt*sink;
                now.vel[2]=-sink;
            }
            now.p[2]=zGoal;
        }
        const ex=now.p[0]-x,ey=now.p[1]-y,ez=now.p[2]-v.altitude;

        const g=v.gravity;
        const up=clamp(g+now.acc[2]+.00125*v.surfaceSpeed*v.verticalSpeed+3*ez+3.1*(now.vel[2]-v.verticalSpeed),2.1,29);
        const vertical=Math.max(4.4,g+next.acc[2]);
        // Damp pitch and yaw corrections with the acceleration already available
        // along the current thrust axis. Use actual tilt to hold vertical thrust.
        const scale=Math.max(4,g+now.acc[2])/Math.max(.14,v.nose.up);
        const drag=.00123*v.surfaceSpeed;
        // After the braking burn, damp residual drift before chasing the last metres.
        const kv=braked ? 3.5 : 1.64, kp=braked ? (descent ? .24 : 1.05) : .72;
        const dx=next.acc[0]+drag*v.eastSpeed+kp*ex+kv*(now.vel[0]-v.eastSpeed)+.82*(now.acc[0]-scale*v.nose.east);
        const dy=next.acc[1]+drag*v.northSpeed+kp*ey+kv*(now.vel[1]-v.northSpeed)+.82*(now.acc[1]-scale*v.nose.north);
        // Start lifting the nose inside the return tunnel. The engine must
        // have enough vertical thrust available when the hard right turn bites.
        const tiltLimit=passed && x>-875 && x<-770 ? 79.4 : 82;
        const aim=clamp(Math.atan2(Math.hypot(dx,dy),vertical)/rad,0,tiltLimit);
        if(!braked && east()>-600 && t>37.161)ap.holdHeading(85.96,1.98);
        else ap.holdHeading((Math.atan2(dx,dy)/rad+360)%360,90-aim);
        c.throttle=clamp(v.mass*up/(v.availableThrust*Math.max(.12,v.nose.up)),.014,1);
        if(!passed && x< -702 && x> -816){
            const aimN=clamp((-81.35-y)*Math.max(60,-v.eastSpeed)/Math.max(35,-836-x),-6,30);
            ap.holdHeading(x>-751?263:286,x>-750?21.6:5.25);
            if(x< -755 && v.nose.north<-.28){
                const a=clamp((v.northSpeed-aimN)*3.4+14,3,63);
                const lift=clamp(10+clamp(.82*(v.northSpeed-aimN-1.8),0,3.8)+4*(71.7-v.altitude)-3.8*v.verticalSpeed,2,24);
                c.throttle=clamp(Math.min(a/-v.nose.north,lift/Math.max(.14,v.nose.up))*v.mass/v.availableThrust,.04,.59);
            }
        }
        if(!passed && x< -797 && x> -934 && v.eastSpeed< -65)ap.holdHeading(113,9.5);
        if(!passed && x< -824 && x> -841 && v.nose.east<-.68 && v.eastSpeed> -84 && v.altitude<72.35)c.throttle=1;
        sample(); await wait.tick();
    }
    sample();c.throttle=0;ap.disengage();
    if(v.landed)c.sas=false;
    terminal.print("Lap",lap.toFixed(2),"s. Peak",Math.round(peak*3.6),"km/h. Pad error",Math.hypot(east(),north()).toFixed(2),"m.");
    phase=v.landed?"Landed":"Stopped";await wait.seconds(4);
}
