// Compact read-only flight model. Output forces are kN, so dividing by
// vessel mass (tonnes) gives acceleration in m/s².
function aeroSample(m, altitude, speed, angleOfAttack) {
    if (!m) throw Error("Call await aero.prepare() first");
    if (![altitude,speed,angleOfAttack].every(Number.isFinite) ||
        speed<0 || angleOfAttack<0 || angleOfAttack>180) throw RangeError("Invalid flight conditions");
    const mix = (a,b,t) => a + t*(b-a);
    if (altitude >= m.ceiling) return {airDensity:0, pressure:0, speedOfSound:0,
        dynamicPressure:0, mach:0, drag:0, lift:0, dragArea:0};
    const h=Math.max(0,140*altitude/m.ceiling), i=Math.min(139,Math.floor(h));
    const at = k => mix(m.atmosphere[3*i+k],m.atmosphere[3*i+k+3],h-i);
    const airDensity=at(0), pressure=at(1), speedOfSound=i===139 ? m.atmosphere[3*i+2] : at(2);
    const mach=speedOfSound>0 ? speed/speedOfSound : 0;
    const dynamicPressure=airDensity*speed*speed/2000;
    let j=0;
    while(j<m.mach.length-2 && m.mach[j+1]<mach) j++;
    const f=Math.min(1,(mach-m.mach[j])/(m.mach[j+1]-m.mach[j]));
    const a=angleOfAttack/5, k=Math.min(35,Math.floor(a));
    const column = p => mix(m.coeff[p],m.coeff[p+2],a-k);
    const coeff = p => mix(column(p),column(p+74),f);
    const re=Math.min(90,Math.max(0,50+10*Math.log10(airDensity*speed)));
    const lo=Math.min(89,Math.floor(re));
    const dragArea=coeff(j*74+2*k)*mix(m.re[lo],m.re[lo+1],re-lo);
    const lift=dynamicPressure*coeff(j*74+2*k+1);
    return {airDensity,pressure,speedOfSound,dynamicPressure,mach,dragArea,
        drag:dynamicPressure*dragArea,lift};
}

// Midpoint integration in a rotating east/north/up frame. Fixed incidence,
// no bank, no thrust. Target is an ASL sphere, so terrain is supplied by the caller.
function coastPrediction(m,v,options) {
    if (!m) throw Error("Call await aero.prepare() first");
    if (options.initial) v={...v,...options.initial};
    if (![v.latitude,v.longitude,v.altitude,v.eastSpeed,v.northSpeed,v.verticalSpeed,v.mass].every(Number.isFinite) ||
        Math.abs(v.latitude)>89.99) throw RangeError("Invalid initial flight state");
    const {angleOfAttack=180, targetAltitude=0, duration=600, step=1}=options;
    if (![targetAltitude,duration,step].every(Number.isFinite) || step<=0 || duration<=0 ||
        duration/step>1500 || !(v.mass>0)) throw RangeError("Use 1 to 1500 steps and positive mass");
    if(options.liftDirection!==undefined && options.liftDirection!=="up" && options.liftDirection!=="down")
        throw RangeError("Choose an up or down lift direction");
    const liftSign=options.liftDirection==="down"?-1:1;
    const rad=Math.PI/180;
    let state=[v.altitude,v.latitude*rad,v.longitude*rad,v.eastSpeed,v.northSpeed,v.verticalSpeed];
    function derivative([h,lat,lon,e,n,u]) {
        const r=m.radius+h,c=Math.cos(lat),spin=m.spin*r*c;
        if(Math.abs(c)<1e-5) throw RangeError("Too close to a pole");
        const inertial=e+spin, speed=Math.hypot(e,n,u), horizontal=Math.hypot(e,n);
        const air=aeroSample(m,h,speed,angleOfAttack);
        const drag=air.drag/(v.mass*Math.max(0.001,speed));
        const lift=liftSign*air.lift/(v.mass*Math.max(0.001,speed));
        const brake=drag + lift*u/Math.max(0.001,horizontal);
        return [u,n/r,e/(r*c),
            -(inertial+spin)*(u-n*Math.tan(lat))/r-e*brake,
            -(n*u+inertial*inertial*Math.tan(lat))/r-n*brake,
            (inertial*inertial+n*n)/r-m.mu/(r*r)-u*drag+horizontal*lift];
    }
    const add=(s,d,t)=>s.map((x,i)=>x+d[i]*t);
    let seconds=0;
    while(seconds<duration && state[0]>targetAltitude) {
        let dt=Math.min(step,duration-seconds);
        const mid=add(state,derivative(state),dt/2);
        const rate=derivative(mid);
        const hit=rate[0]<0 && state[0]+dt*rate[0]<=targetAltitude;
        if(hit) dt=(targetAltitude-state[0])/rate[0];
        state=add(state,rate,dt);
        seconds+=dt;
        if(hit) {state[0]=targetAltitude;break;}
    }
    const [altitude,lat,lon,eastSpeed,northSpeed,verticalSpeed]=state;
    return {seconds,altitude,latitude:lat/rad,longitude:((lon/rad+180)%360+360)%360-180,
        eastSpeed,northSpeed,verticalSpeed,reached:altitude<=targetAltitude};
}
