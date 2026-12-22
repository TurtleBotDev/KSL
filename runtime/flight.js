// The host advances one simulation frame, drains Promise continuations, then
// collects one batch of outputs. No callbacks from scripts into Unity.
const {install, advance, collect} = (() => {
    let factories, started = false, done = false, failure, ticks = 0, stage = false;
    let range, release=false;
    const vessel = {orbit:{}, physicsRange(km) {
        range=check(km,0,250);
    }, decouplePort() {
        if(!vessel.active)throw Error("Only the active craft can release a port");
        release=true;
    }, stage() {
        if (!vessel.active) throw Error("Only the active craft can stage");
        stage = true;
    }};
    const time = {}, extra = {}, commands = {}, controls = {};
    const lines = [], waits = [], inputs = [], widgets = [], modules = new Map();
    const check = (n, a, b) => {
        if (!Number.isFinite(n) || n < a || n > b) throw RangeError("Expected " + a + " to " + b);
        return n;
    };
    for (const name of ["throttle","pitch","yaw","roll","sas","rcs","gear","brakes","chaseCamera"]) {
        Object.defineProperty(controls, name, {
            get: () => commands[name],
            set(value) {
                if (value == null) { delete commands[name]; return; }
                if (["gear","sas","rcs","brakes","chaseCamera"].includes(name)) {
                    if (typeof value !== "boolean") throw TypeError(name + " requires a boolean");
                } else check(value, name === "throttle" ? 0 : -1, 1);
                if (name === "yaw" || name === "pitch") disengage();
                commands[name] = value;
            }
        });
    }
    controls.propeller = (rpm, degrees, torque = 100) => {
        check(rpm,0,460); check(degrees,-60,60); check(torque,0,100);
        commands.propRPM=rpm; commands.bladePitch=degrees; commands.motorLimit=torque;
    };
    controls.actionGroup = (number,on) => {
        if(!Number.isInteger(number) || typeof on!=="boolean")throw TypeError("Expected a custom action group and a boolean");
        commands["custom"+String(check(number,1,10)).padStart(2,"0")]=on;
    };
    function disengage() { delete commands.heading; delete commands.elevation; }
    const autopilot = {
        holdHeading(degrees, pitch) {
            commands.heading = check(degrees,0,360);
            commands.elevation = check(pitch,-90,90);
            delete commands.pitch;
            delete commands.yaw;
        }, disengage
    };
    function print(...messages) {
        lines.push(messages.map(String).join(" ").slice(0,1024));
        if (lines.length > 100) lines.shift();
    }
    function until(test) {
        return new Promise((resolve,reject) => waits.push({test,resolve,reject}));
    }
    function delay(key, seconds) {
        const target = time[key] + check(seconds,0,Number.MAX_VALUE);
        return until(() => time[key] >= target);
    }
    const wait = {
        tick: () => until(() => true), until,
        seconds: s => delay("seconds",s), realSeconds: s => delay("realSeconds",s)
    };
    const terminal = {
        print,
        input(prompt = ">") { print(prompt); return new Promise(resolve => inputs.push(resolve)); }
    };
    const ui = {
        label: (text, read) => { widgets.push({text, read}); },
        section: text => { widgets.push({text,section:true}); },
        metric: (text,read,tone="normal") => { widgets.push({text,read,tone,metric:true}); },
        button: (text, action) => { widgets.push({text, action}); },
        clear: () => { widgets.length = 0; }
    };
    globalThis.console = {log:print, warn:print, error:print};
    let rate, target;
    function active() {
        if (!vessel.active) throw Error("Warp requires the active vessel");
    }
    const warp = {
        get rate() { return time.rate; },
        get physics() { return time.physics; },
        get automatic() { return time.autoWarp; },
        setRate(x) { active(); rate=check(x,1,Number.MAX_VALUE); target=undefined; },
        cancel() { warp.setRate(1); },
        forSeconds(seconds) { return warp.to(time.universal + check(seconds,0,Number.MAX_VALUE)); },
        to(ut) {
            active();
            if (!Number.isFinite(ut) || ut <= time.universal) throw RangeError("Choose a future UT");
            target=ut;
            rate=undefined;
            const requested = time.tick;
            return until(() => time.universal >= ut || (time.tick > requested+2 && !time.autoWarp && time.rate===1))
                .then(() => time.universal >= ut-0.25);
        }
    };
    let sampleAero = false, model;
    const aero = {
        sample: (altitude,speed,angleOfAttack) => aeroSample(model,altitude,speed,angleOfAttack),
        coast: (options={}) => coastPrediction(model,vessel,options),
        get hasWings() { return model?.wings; },
        async prepare() {
            model = undefined;
            sampleAero = true;
            await wait.tick();
            if (!model) throw Error("No aero model received");
        }
    };
    let readTanks=false, pump, tanks=[], pumped=0;
    const fuel = {
        deltaV(ispSeconds) {
            if (!Number.isFinite(ispSeconds) || ispSeconds<=0) throw RangeError("Positive Isp in seconds required");
            // Stock LF/Ox mixture, 0.005 t per unit. Keep excess fuel in the dry mass.
            const usable=Math.min(vessel.liquidFuel/90,vessel.oxidizer/110);
            return usable>0 && vessel.mass>usable ?
                9.80665*ispSeconds*Math.log(vessel.mass/(vessel.mass-usable)) : 0;
        },
        async read() {
            readTanks=true;
            await wait.tick();
            return tanks;
        },
        async transfer(from,to,resource,units) {
            if (pump) throw Error("Await the previous transfer first");
            if (![from,to].every(id=>Number.isInteger(id)&&id>0&&id<=4294967295) || from===to)
                throw Error("Choose two different tanks");
            if (resource!=="LiquidFuel" && resource!=="Oxidizer") throw Error("Unsupported propellant");
            pump=[from,to,resource,check(units,Number.MIN_VALUE,Number.MAX_VALUE)].join(",");
            await wait.tick();
            return pumped;
        }
    };
    let pendingArm, nodes=[], armed=false;
    const computers = {
        list: () => nodes.map(n=>({...n})),
        get armed(){return armed;},
        async arm(id,program,{focus=false}={}) {
            if(armed || pendingArm)throw Error("Already arming a computer");
            if(!vessel.active || !nodes.some(n=>n.id===id) || typeof focus!=="boolean" ||
               typeof program!=="string" || !program || program.length>160 || /[\\/\t\r\n]/.test(program))
                throw Error("Choose a computer and a loaded program on the active vessel");
            pendingArm=id+"\t"+(focus?1:0)+"\t"+program;
            await until(()=>armed);
        }
    };
    // Only data crosses the VM boundary. Each port carries the newest sample.
    let packets=[], servos=[];
    const outgoing=new Map(), subscribed=new Set(), moves=new Map();
    const portNumber=n=>{
        if(!Number.isInteger(n))throw TypeError("Use an integer radio port");
        return check(n,1,65535);
    };
    const radio={
        broadcast(port,data){
            portNumber(port);
            const value=JSON.stringify(data);
            if(!value || value.length>512)throw RangeError("Send at most 512 JSON characters");
            if(!outgoing.has(port) && outgoing.size>=8)throw RangeError("Eight sends per tick");
            outgoing.set(port,value);
        },
        read(port,maxAge=.25){
            portNumber(port);check(maxAge,0,2);
            if(!subscribed.has(port) && subscribed.size>=8)throw RangeError("Eight receive ports");
            subscribed.add(port);
            const msg=packets.find(p=>p.port===port && p.age<=maxAge);
            return msg && {from:msg.from, age:msg.age, data:JSON.parse(msg.json)};
        }
    };
    const robotics={
        servos:()=>servos.map(p=>({...p})),
        rotate(id,degrees,speed){
            const p=servos.find(p=>p.id===id);
            if(!p)throw Error("Select a servo on this vessel");
            check(degrees,p.min,p.max);
            if(speed===undefined)speed=p.speed;
            check(speed,p.minSpeed,p.maxSpeed);
            if(!moves.has(id)&&moves.size>=16)throw RangeError("Sixteen servo moves per tick");
            moves.set(id,[degrees,speed]);
        }
    };
    const api = {radio,robotics,computers,fuel,aero,warp, controls, vessel, autopilot, wait, terminal, time, ui, extra};
    function load(name) {
        if (modules.has(name)) return modules.get(name).exports;
        if (!factories.has(name)) throw Error("Cannot find " + name);
        const module = {exports:{}};
        modules.set(name, module);
        factories.get(name)(id => {
            if (id === "ksl") return api;
            if (!id.startsWith("./") && !id.startsWith("../")) throw Error("Unsupported import " + id);
            const parts = name.split("/").slice(0,-1);
            for (const part of id.split("/")) {
                if (part === "..") { if (!parts.pop()) throw Error("Import outside program"); }
                else if (part && part !== ".") parts.push(part);
            }
            const path = parts.join("/").replace(/\.(ts|js)$/, "");
            return load(factories.has(path + ".ts") ? path + ".ts" : path + "/index.ts");
        },module,module.exports);
        return module.exports;
    }
    const failed = e => { failure = String(e) + (e && e.stack ? "\n"+e.stack : ""); };
    function advance(frame, click, input) {
        Object.assign(vessel.orbit,frame.orbit);
        delete frame.orbit;
        Object.assign(time,frame.time,{tick:++ticks});
        delete frame.time;
        Object.assign(extra,frame.extra);
        delete frame.extra;
        if (frame.aeroTable) { model=frame.aeroTable; delete frame.aeroTable; }
        tanks=frame.tankData||[];
        pumped=frame.pumped;
        delete frame.tankData;
        delete frame.pumped;
        packets=frame.packets||[]; delete frame.packets;
        servos=frame.servos||[]; delete frame.servos;
        nodes=frame.computers||[];
        armed=!!frame.armed;
        delete frame.computers;
        delete frame.armed;
        Object.assign(vessel,frame);
        vessel.aero.angleOfAttack = vessel.surfaceSpeed>0.1 && vessel.aero.airDensity>0 ?
            Math.acos(Math.min(1,Math.max(-1,(vessel.nose.up*vessel.verticalSpeed +
                vessel.nose.east*vessel.eastSpeed + vessel.nose.north*vessel.northSpeed) / vessel.surfaceSpeed))) * 180/Math.PI : undefined;
        if (!started) {
            started = true;
            const main = load("main.ts").main;
            if (typeof main !== "function") throw Error("Define export async function main() in main.ts");
            Promise.resolve(main()).then(() => {done=true;},failed);
            return;
        }
        const pending = waits.splice(0);
        if (input !== null && inputs.length) inputs.shift()(input);
        if (widgets[click]?.action) Promise.resolve(widgets[click].action()).catch(failed);
        for (const job of pending) {
            try { if (job.test()) job.resolve(); else waits.push(job); }
            catch (e) { job.reject(e); }
        }
    }
    function collect() {
        if (failure !== undefined) throw Error(failure);
        const out = [];
        const append = (key,value) => out.push(key + " " + encodeURIComponent(String(value).slice(0,2048)));
        for (const [k,v] of Object.entries(commands)) append(k,v);
        for(const port of subscribed)append("listen",port);
        for(const [port,value] of outgoing)append("send",port+"\t"+value);
        for(const [id,[target,speed]] of moves)append("servo",id+","+target+","+speed);
        outgoing.clear();moves.clear();
        for (const message of lines.splice(0)) append("log",message);
        if (rate !== undefined) { append("rate",rate); rate=undefined; }
        if (target !== undefined) { append("warpTo",target); target=undefined; }
        if (readTanks) {readTanks=false;append("readTanks",1);}
        if (pump) {append("pump",pump);pump=undefined;}
        if (sampleAero) { sampleAero=false; append("sampleAero",1); }
        if (pendingArm) {append("arm",pendingArm);pendingArm=undefined;}
        if (range!==undefined) {append("range",range);range=undefined;}
        if(release){append("decouplePort",1);release=false;}
        if (stage) { append("stage",1); stage = false; }
        if (done) append("done",1);
        if (inputs.length) append("input",1);
        for (const w of widgets) {
            if (w.section) append("section",w.text);
            else if (w.metric) {
                const tone=typeof w.tone==="function" ? w.tone() : w.tone;
                append("metric",String(tone).slice(0,16).replace(/\t/g," ")+"\t"+
                    String(w.text).slice(0,100).replace(/\t/g," ")+"\t"+w.read());
            } else append(w.action ? "button" : "label", w.text + (w.read ? "   " + w.read() : ""));
        }
        return out.join("\n");
    }
    return {install: table => {factories=table;}, advance, collect};
})();
