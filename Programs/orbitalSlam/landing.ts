import { autopilot, controls, terminal, time, ui, vessel, wait } from "ksl";
import { limit, offset, rad } from "./predict";

function steer(ax: number, ay: number, vertical: number, tiltLimit: number) {
    const tilt=Math.min(tiltLimit*rad, Math.atan2(Math.hypot(ax,ay),vertical));
    autopilot.holdHeading((Math.atan2(ax,ay)/rad+360)%360,90-tilt/rad);
    controls.throttle=limit(vertical*vessel.mass/(vessel.availableThrust*Math.cos(tilt)),0,1);
}

export async function main() {
    let phase="Line up", ignition=0, error=0;
    ui.label("Flight",()=>phase);
    ui.label("Pad",()=>error.toFixed(1)+" m");
    ui.label("Height",()=>vessel.clearance.toFixed(0)+" m");
    ui.label("Burn at",()=>ignition.toFixed(0)+" m");
    ui.label("Vertical",()=>vessel.verticalSpeed.toFixed(1)+" m/s");
    const start=time.seconds;
    // Spend a short pulse matching the sideways velocity needed for the
    // upcoming free fall. Don't support the rocket all the way to the deck.
    while(vessel.clearance>1500 && time.seconds-start<9 && !vessel.landed) {
        const {x,y}=offset(vessel.latitude,vessel.longitude);
        error=Math.hypot(x,y);
        const down=-vessel.verticalSpeed;
        const fall=(Math.sqrt(down*down+2*vessel.gravity*vessel.clearance)-down)/vessel.gravity;
        const lead=0.92*fall+1.5;
        const dx=-x/lead-vessel.eastSpeed, dy=-y/lead-vessel.northSpeed;
        const upright=vessel.nose.up>0.998;
        if(time.seconds-start>3 && Math.hypot(dx,dy)<0.9 && upright) break;
        steer(0.75*dx,0.75*dy,8.5,time.seconds-start>7 ? 0 : 56);
        await wait.tick();
    }
    controls.throttle=0;
    autopilot.holdHeading(0,90);
    const free=time.seconds;
    phase="Free fall";
    terminal.print("Engines idle at",vessel.clearance.toFixed(0),"m. Predicting ignition.");
    let lit=false;
    while(!vessel.landed) {
        const {x,y}=offset(vessel.latitude,vessel.longitude);
        error=Math.hypot(x,y);
        const h=vessel.clearance, down=-vessel.verticalSpeed, g=vessel.gravity;
        const vx=vessel.eastSpeed,vy=vessel.northSpeed;
        const thrust=vessel.availableThrust/vessel.mass;
        if(h<350) controls.gear=true;
        const net=Math.max(0.1,0.79*thrust-g);
        const delay=0.13+2*time.delta;
        const closing=Math.max(0,down+delay*g);
        ignition=closing*closing/(2*net)+closing*delay+2;
        // Also leave enough time to arrest lateral motion. Test whether
        // one curved burn could still reach zero position and velocity.
        const duration=2*h/Math.max(1,down+1);
        const miss=Math.hypot(x+vx*duration/2,y+vy*duration/2);
        const align=1.6 + Math.sqrt(miss/1.9) + 0.09*Math.hypot(vx,vy);
        if(!lit && down>0 && (h<=ignition || duration<=align)) {
            lit=true;
            phase="Hoverslam";
            terminal.print("Coasted",(time.seconds-free).toFixed(1),"s. Ignition at",
                h.toFixed(1),"m, descending",down.toFixed(1),"m/s.");
        }
        if(lit) {
            const t=Math.max(3.2,0.74*duration);
            const ax=-6*x/(t*t)-4*vx/t, ay=-6*y/(t*t)-4*vy/t;
            const drag=vessel.aero.drag/vessel.mass*down/Math.max(1,vessel.surfaceSpeed);
            const room=Math.max(0.3,h-0.55-down*0.048);
            const vertical=g+(h<1.7 ? 2.6*(down-1) : (down*down-1)/(2*room)-drag);
            const tilt= Math.min(23,Math.max(0,(h-3)*1.1),
                Math.acos(limit(vertical/Math.max(thrust,0.1),0,1))/rad);
            steer(ax,ay,Math.max(g*0.15,vertical),tilt);
        }
        await wait.tick();
    }
    controls.throttle=0;
    autopilot.disengage();
    terminal.print("Contact. Pad error",error.toFixed(2),"m.");
}
