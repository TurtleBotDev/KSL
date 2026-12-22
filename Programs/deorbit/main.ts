import { aero, autopilot, controls, terminal, vessel, wait, time, ui, warp } from "ksl";
import { main as hoverslam } from "./landing";

// Experimental powered descent for a fuelled-up Kerbin booster in a low,
// circular, eastbound equatorial orbit. Does not activate engines or stage.
const padLat = -0.09720777, padLon = -74.5576754;
const rad = Math.PI / 180, spin = 2 * Math.PI / 21549.425;
const clamp = (v: number, min: number, max: number) => Math.max(min, Math.min(max, v));
const longitude = () => ((vessel.longitude - padLon + 540) % 360 - 180) * rad;
const range = () => Math.hypot(longitude(), (vessel.latitude - padLat)*rad)*600000;

// Smooth, time-parameterized descent. Use the same atmosphere as the coast
// predictor, but account for engine braking and the planet's rotation here.
const p = 2.35, b = 2.05;
// Finish the horizontal transfer before the high-pressure part of entry.
const transfer = 0.68;
const along = (q: number) => Math.max(0, 1-(1-q)/transfer);
function path(q: number, high: number, T: number) {
    return {
        h: 82 + high * q**p * (p+1-p*q),
        u: -high*p*(p+1)*q**(p-1)*(1-q)/T,
        a: high*p*(p+1)*q**(p-2)*(p-1-p*q)/(T*T)
    };
}
function forecast(high: number, rate: number, T: number) {
    let peak=0, margin=Infinity, mass=vessel.mass;
    for (let i=0; i<120; i++) {
        const q=1-i/120, {h,u,a}=path(q,high,T), r=600000+h;
        const e=r*rate*along(q)**b, horizontal=e+spin*r;
        const speed=Math.hypot(e,u);
        const air=aero.sample(h,speed,180);
        peak=Math.max(peak,air.dynamicPressure);
        const east=-b*r*rate*along(q)**(b-1)/(T*transfer)+2*u*horizontal/r;
        const up=a+3.5316e12/(r*r)-horizontal**2/r;
        const force=Math.hypot(east*mass+air.drag*e/speed,up*mass+air.drag*u/speed);
        if(h<20000 && h>4000) margin=Math.min(margin,up+air.drag*u/(speed*mass));
        mass-=force*T/120/(9.81*(315-20*air.pressure/101.325));
    }
    return {peak, margin, mass};
}
export async function main() {
    if (!aero) { terminal.print("Restart KSP to load KSL 0.3 or later."); return; }
    if (!vessel.active || vessel.body!=="Kerbin" || vessel.landed ||
        Math.abs(vessel.altitude-150000)>2500 || Math.abs(vessel.verticalSpeed)>8 ||
        Math.abs(vessel.eastSpeed-1951)>15 || Math.abs(vessel.latitude)>0.3 ||
        Math.abs(vessel.northSpeed)>10 || vessel.availableThrust/vessel.mass<34) {
        terminal.print("Start in a 150 km eastbound equatorial Kerbin orbit with engines active at zero throttle.");
        return;
    }
    warp.cancel();
    await aero.prepare();
    if (aero.hasWings) { terminal.print("Body drag model requires a wingless booster."); return; }
    const rate=vessel.eastSpeed/(600000+vessel.altitude);
    const high=vessel.altitude-82;
    let T=250;
    let plan=forecast(high,rate,T);
    while (T<285 && (plan.peak>32 || plan.margin<2.5)) {
        T+=5;
        plan=forecast(high,rate,T);
    }
    const reserve=plan.mass-(vessel.mass-Math.min(vessel.liquidFuel/90,vessel.oxidizer/110));
    terminal.print("Descent",T,"s. Predicted peak Q",plan.peak.toFixed(1),"kPa. Fuel margin",reserve.toFixed(1),"t.");
    if(reserve<1.25 || plan.peak>42 || plan.margin<0) {
        terminal.print("Insufficient fuel or control margin. Remaining in orbit.");
        return;
    }
    const lead=rate*T*transfer/(b+1);
    const pitch=-Math.atan2(high*p*(p+1)/(T*T), b*vessel.eastSpeed/(T*transfer))/rad;
    let phase="Align", eta=0;
    ui.label("Flight",()=>phase);
    ui.label("Pad",()=> (range()/1000).toFixed(2)+" km");
    ui.label("Burn",()=>eta.toFixed(0)+" s");
    ui.label("Q",()=>vessel.aero.dynamicPressure.toFixed(1)+" kPa");
    controls.sas=false;
    controls.throttle=0;
    autopilot.holdHeading(270,pitch);
    terminal.print("Aligning. Waiting for burn longitude", (padLon-lead/rad).toFixed(3));
    let previous=0;
    for(;;) {
        const until=((-longitude()-lead+2*Math.PI)%(2*Math.PI))/rate;
        const aligned=-vessel.nose.east*Math.cos(pitch*rad)+vessel.nose.up*Math.sin(pitch*rad)>0.999;
        if ((until<=time.delta || (previous>0 && previous<1 && until>100)) && aligned) break;
        eta=previous=until;
        phase=aligned ? "Coast" : "Align";
        if(!vessel.active || vessel.availableThrust<=0) return;
        await wait.tick();
    }

    const start=time.seconds, startLat=(vessel.latitude-padLat)*rad;
    const startHigh=vessel.altitude-82;
    terminal.print("Ignition at",vessel.longitude.toFixed(4),"deg");
    let peak=0;
    while(vessel.altitude>2000 && time.seconds-start<T+60) {
        eta=T-(time.seconds-start);
        const q=clamp(eta/T,0,1);
        const {h,u,a}=path(q,startHigh,T);
        const r=600000+vessel.altitude;
        const e=vessel.eastSpeed, n=vessel.northSpeed, v=vessel.verticalSpeed;
        const lat=vessel.latitude*rad;
        const f=along(q);
        const x=r*(longitude()+lead*f**(b+1));
        const y=r*((vessel.latitude-padLat)*rad-startLat*f*f*(3-2*f));
        const z=vessel.altitude-h;
        const targetEast=r*rate*f**b, targetNorth=-6*r*startLat*f*(1-f)/(T*transfer);
        const inertial=e+spin*r*Math.cos(lat);
        const gain=clamp(2/Math.max(1,eta),0.095,0.30);
        const track=(offset: number, error: number) => -gain*gain*offset-1.9*gain*error;
        const ax=-b*r*rate*f**(b-1)/(T*transfer) + 2*inertial*(v-n*Math.tan(lat))/r + track(x,e-targetEast);
        const ay=(f>0 ? 6*r*startLat*(1-2*f)/(T*T*transfer*transfer) : 0) + (2*n*v+inertial**2*Math.tan(lat))/r + track(y,n-targetNorth);
        const az=a+vessel.gravity-(inertial**2+n*n)/r+track(z,v-u);
        const speed=Math.max(1,vessel.surfaceSpeed);
        const air=aero.sample(vessel.altitude,speed,vessel.aero.angleOfAttack ?? 180);
        const drag=(0.8*vessel.aero.drag+0.2*air.drag)/(speed*vessel.mass);
        peak=Math.max(peak,vessel.aero.dynamicPressure);
        const east=ax+drag*e, north=ay+drag*n;
        const up=vessel.altitude<30000 ? Math.max(2.2,az+drag*v) : az+drag*v;
        const lateral=Math.hypot(east,north);
        const angle=Math.atan2(up,lateral)/rad;
        const bearing=(Math.atan2(east,north)/rad+360)%360;
        // When the air has more steering authority than the engines, a
        // large commanded tilt can create lift in the opposite direction.
        const retro=Math.atan2(-v,Math.hypot(e,n))/rad;
        const pressure=clamp((vessel.aero.dynamicPressure-6)/9,0,1);
        const corrected=angle*(1-pressure) + retro*pressure;
        const elevation=vessel.altitude<26000 ? Math.max(65,corrected) : angle;
        const direction=pressure>0.5 ? (Math.atan2(-e,-n)/rad+360)%360 : bearing;
        autopilot.holdHeading(direction,elevation);
        if(vessel.availableThrust<=0) { controls.throttle=0; terminal.print("Lost thrust."); return; }
        const demand=vessel.altitude<26000 ? up/Math.sin(elevation*rad) : Math.hypot(lateral,up);
        controls.throttle=clamp(demand*vessel.mass/vessel.availableThrust,0,1);
        phase=vessel.altitude>70000 ? "Deorbit" : "Entry";
        await wait.tick();
    }
    ui.clear();
    terminal.print("Peak Q",peak.toFixed(1),"kPa. Handoff",range().toFixed(1),"m from pad.");
    await hoverslam();
}
