import { autopilot, controls, terminal, time, ui, vessel, wait, warp, aero } from "ksl";
import { ballistic, limit, offset, rad, scale, stoppingPoint, wrap } from "./predict";
import { main as hoverslam } from "./landing";

// Kerbin, 150 km equatorial orbit. Activated Vector engines. No staging.
// Preserve a long ballistic aim point until there is enough air to measure drag.
const impulse = 185;
// Reserve downrange distance for the entry burn that protects the engines.
const overshoot = 74000;
function point(east: number, north: number, up: number) {
    const h = (Math.atan2(east,north)/rad+360)%360;
    autopilot.holdHeading(h,Math.atan2(up,Math.hypot(east,north))/rad);
}
function retrograde() {
    point(-vessel.eastSpeed,-vessel.northSpeed,-vessel.verticalSpeed);
}
export async function main() {
    if (!aero) { terminal.print("Restart KSP to load KSL 0.3 or later."); return; }
    if (!vessel.active || vessel.landed || vessel.body!=="Kerbin" ||
        Math.abs(vessel.altitude-150000)>2000 || Math.abs(vessel.verticalSpeed)>5 ||
        Math.abs(vessel.eastSpeed-1951)>10 || Math.abs(vessel.northSpeed)>6 ||
        Math.abs(vessel.latitude)>0.2 || vessel.availableThrust/vessel.mass<35) {
        terminal.print("Use a circular 150 km eastbound Kerbin orbit, equatorial, engines active.");
        return;
    }
    if (Math.min(vessel.liquidFuel/90,vessel.oxidizer/110)<0.45*vessel.mass) {
        terminal.print("Too little stock propellant for this experimental flight.");
        return;
    }
    warp.cancel();
    await aero.prepare();
    if (aero.hasWings) {terminal.print("Use a wingless booster."); return;}
    const initial=vessel.mass;
    const after=initial*Math.exp(-impulse/(315*9.81));
    const east=vessel.eastSpeed-impulse;
    const ref=ballistic(east,0,after);
    await wait.tick();
    const northSlope=ballistic(east,1,after).y-ref.y;
    const north=limit(-ref.y/northSlope,-8,8);
    const correction=north-vessel.northSpeed;
    const duration=impulse*initial/vessel.availableThrust;
    const rate=vessel.eastSpeed/(vessel.altitude+600000);
    let phase="Align", miss=ref.x, eta=0, correcting=false;
    ui.label("Flight",()=>phase);
    ui.label("East",()=>miss.toFixed(0)+" m");
    ui.label("Time",()=>eta.toFixed(0)+" s");
    ui.label("Fuel",()=>(initial-vessel.mass).toFixed(2)+" t used");
    terminal.print("Ballistic target long by",overshoot,"m. Deorbit",impulse,"m/s.");
    controls.sas=false;
    controls.throttle=0;
    point(-impulse,correction,0);
    const seconds=(wrap((overshoot-ref.x)/scale)*rad+2*Math.PI)%(2*Math.PI)/rate;
    const window=time.universal+seconds-duration*0.5;
    let next=window;
    while(true) {
        eta=next-time.universal;
        const aligned=(-vessel.nose.east*impulse+vessel.nose.north*correction)/Math.hypot(impulse,correction)>0.9998;
        phase=aligned ? "Coast" : "Align";
        if (eta<=0) {
            if (eta > -0.15 && aligned) break;
            next+=2*Math.PI/rate;
        }
        if(!vessel.active || vessel.availableThrust<=0) return;
        await wait.tick();
    }
    phase="Deorbit";
    const begin=time.seconds;
    terminal.print("Burn at",vessel.longitude.toFixed(3),"deg.");
    // Leave a few m/s for precise, low-throttle trimming using live predictions.
    while(vessel.eastSpeed>east+6 && time.seconds-begin<duration+2) {
        controls.throttle=limit((vessel.eastSpeed-east-6)*initial/(vessel.availableThrust*0.12),0.03,1);
        await wait.tick();
    }
    controls.throttle=0;
    const burnEnd=vessel.mass;
    terminal.print("Deorbit cost",(initial-burnEnd).toFixed(2),"t");
    let update=0,trim=0,peak=0,report=0;
    let entered=false, protectedEntry=false, entryCost=0, entryMass=0;
    while(vessel.altitude>16000) {
        if(!entered && vessel.altitude<36500) {
            entered=true;
            entryMass=vessel.mass;
            update=0;
            terminal.print("Entry burn at",vessel.surfaceSpeed.toFixed(0),"m/s.");
        }
        if(time.seconds>=update) {
            const result=ballistic();
            miss=result.x;
            eta=result.seconds;
            // One m/s of retrograde impulse can move the impact by kilometres
            // in space. Re-estimate that sensitivity as the atmosphere thickens.
            const high=vessel.altitude>70000;
            if (entered && !protectedEntry && (miss < 8000 || vessel.surfaceSpeed < 1020)) {
                protectedEntry=true;
                entryCost=entryMass-vessel.mass;
                terminal.print("Entry cost",entryCost.toFixed(2),"t. Coasting at",vessel.surfaceSpeed.toFixed(0),"m/s.");
            }
            const target=!entered ? overshoot : protectedEntry ? 6250 : 7300;
            const error=miss-target;
            const threshold=high ? 190 : 500;
            trim=0;
            if(entered && !protectedEntry) {
                trim=limit(error/1800,0.16,1);
            } else if(result.reached && error>threshold && error<120000 && vessel.verticalSpeed<5) {
                const forward=ballistic(vessel.eastSpeed-1);
                const sensitivity=Math.max(5,miss-forward.x);
                const desired=0.55*error/sensitivity;
                trim=limit(desired*vessel.mass/(0.25*vessel.availableThrust),0,0.065);
            }
            if(time.seconds>=report) {
                terminal.print("Predicted miss E/N",miss.toFixed(0),result.y.toFixed(0),"m at",vessel.altitude.toFixed(0),"m");
                report=time.seconds+(high?100:35);
            }
            correcting=trim>0;
            update=time.seconds+(entered && !protectedEntry ? 0.10 : correcting ? 0.25 : high ? 2 : 0.7);
        }
        retrograde();
        controls.throttle=trim;
        peak=Math.max(peak,vessel.aero.dynamicPressure);
        phase=entered && !protectedEntry ? "Entry burn" : correcting ? "Trim" : vessel.altitude>=70000 ? "Coast" : "Entry";
        await wait.tick();
    }
    controls.throttle=0;
    const brakeMass=vessel.mass;
    let lit=false, throttle=0;
    update=0;
    while(vessel.altitude>300 && vessel.surfaceSpeed>58) {
        retrograde();
        peak=Math.max(peak,vessel.aero.dynamicPressure);
        if(time.seconds>=update) {
            const full=stoppingPoint(1);
            miss=full.x;
            // Keep a little throttle headroom to shorten or lengthen the burn.
            if(!lit && (full.x>-900 || full.h<1150)) {
                lit=true;
                terminal.print("Ignition at",vessel.altitude.toFixed(0),"m. Peak Q",peak.toFixed(1),"kPa.");
            }
            if(lit) {
                let lo=0.44,hi=1;
                for(let i=0;i<6;i++) {
                    const mid=(lo+hi)/2;
                    const stop=stoppingPoint(mid);
                    if(stop.x> -45 || stop.h<700) lo=mid;
                    else hi=mid;
                }
                throttle=hi;
            }
            update=time.seconds+0.18;
        }
        phase=lit ? "Braking" : "Entry";
        controls.throttle=throttle;
        await wait.tick();
    }
    ui.clear();
    const pos=offset(vessel.latitude,vessel.longitude);
    terminal.print("Trim",(burnEnd-brakeMass-entryCost).toFixed(2),"t. Handoff",Math.hypot(pos.x,pos.y).toFixed(1),"m.");
    await hoverslam();
    terminal.print("Landing",(brakeMass-vessel.mass).toFixed(2),"t. Total",(initial-vessel.mass).toFixed(2),"t.");
}
