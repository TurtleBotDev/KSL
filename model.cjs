// Original KSL pocket terminal, dimensions in millimetres. No external assets.
// Emit a PartTools v5 mesh with a single palette texture and a box collider.
const fs = require("node:fs"), zlib = require("node:zlib");
const positions=[], normals=[], uvs=[], triangles=[];
const palette=["212733","4b5865","95a0a8","e2dfcc","fff7e7","0c1824","183e46","61ffcc","e28a42","99b3b7"];
function face(points,c) {
    const start=positions.length/3;
    const diff=p=>p.map((n,i)=>n-points[0][i]);
    const [x,y,z]=diff(points[1]), [a,b,d]=diff(points[2]);
    const n=[y*d-z*b,z*a-x*d,x*b-y*a], len=Math.hypot(...n);
    for(const p of points){
        positions.push(...p.map(v=>v/1000));
        normals.push(...n.map(v=>v/len));
        uvs.push((c+.5)/16,.5);
    }
    for(let j=2;j<points.length;j++)triangles.push(start,start+j-1,start+j);
}
// Local +Z faces away from the hull. Screen-right is -X.
function casework(cx,cy,z,w,h,depth,color,corner=1,bevel=0) {
    const ring=(level,inset)=>{
        const x=w/2-inset, y=h/2-inset, r=Math.min(corner,x*.7,y*.7);
        return [[x-r,y],[-x+r,y],[-x,y-r],[-x,-y+r],[-x+r,-y],[x-r,-y],[x,-y+r],[x,y-r]]
            .map(([u,v])=>[u-cx,v+cy,level]);
    };
    let last=ring(z,0);
    face([...last].reverse(),color);
    const steps=bevel?[[z+depth-bevel,0],[z+depth,bevel]]:[[z+depth,0]];
    for(const [end,inset] of steps){
        const next=ring(end,inset);
        for(let i=0;i<8;i++){
            let j=(i+1)%8;
            face([last[i],last[j],next[j],next[i]],color);
        }
        last=next;
    }
    face(last,color);
}
function mark(x,y,z,w,h,c) {
    face([[-x+w/2,y+h/2,z],[-x-w/2,y+h/2,z],[-x-w/2,y-h/2,z],[-x+w/2,y-h/2,z]],c);
}
// Four mounting ears, steel screws, graphite back, warm ceramic shell.
for(const s of [-1,1]) for(const t of [-1,1]){
    casework(98*s,74*t,0,52,32,12,1,5,2);
    casework(112*s,74*t,12,13,13,4,2,4,1);
    mark(112*s,74*t,16.2,8,2,0);
}
casework(0,0,1,196,216,36,0,13,5);
casework(0,0,28,202,218,65,3,14,6);
casework(0,0,90,197,214,7,1,12,2);
casework(0,0,96,202,218,24,3,12,5);
casework(0,24,119,172,137,6,2,10,2);
casework(0,24,124,157,124,4,0,12,1);
casework(0,24,128,144,111,2,5,13);
mark(-1,60,130.4,110,3,6);
mark(-40,60,130.6,32,3,7);
const glyphs=["10001100101010011000101001001010001","11111100001000011111000010000111111","10000100001000010000100001000011111"];
glyphs.forEach((bits,k)=>[...bits].forEach((v,i)=>{
    if(v==="1")mark(-52+k*38+(i%5)*6,43-6*Math.floor(i/5),130.5,6.05,6.05,7);
}));
for(let i=0;i<7;i++) mark(-49+15*i,-12,130.5,10,4,i<5?7:6);
casework(-23,-70,119,125,34,3,2,3);
for(let i=0;i<9;i++)casework(-73+i*12.5,-70,122,6.5,25,2,0,2);
casework(63,-70,119,32,32,6,1,7,1);
casework(63,-70,125,22,22,5,8,5,2);
mark(63,-70,130.2,3,10,4);
for(const s of [-1,1]) for(let i=0;i<9;i++)casework(101*s,60-i*13,42,2,5,36,1);
for(let i=0;i<10;i++)casework(-63+i*14,109,42,6,2,35,1);

const file=Buffer.alloc(1024*1024);
let o=0;
function byte(n){o=file.writeUInt8(n,o);}
function ints(...vals){for(const v of vals)o=file.writeInt32LE(v,o);}
function floats(...vals){for(const v of vals)o=file.writeFloatLE(v,o);}
function str(s){byte(s.length);o+=file.write(s,o);}
function transform(name){str(name); floats(0,0,0, 0,0,0,1, 1,1,1);ints(24);str("Untagged");ints(0);}
ints(76543,5);str("KSL");transform("KSL");
ints(0);transform("terminal");
ints(28);byte(0);floats(.21,.218,.13,0,0,.065);
ints(7,13,positions.length/3,1,14); floats(...positions);
ints(15);floats(...uvs);
ints(17);floats(...normals);
ints(19,triangles.length,...triangles,22,8);byte(1);byte(1);ints(1,0,1);
ints(10,1);str("Ivory");str("KSP/Diffuse");ints(2);
str("_Color");ints(0);floats(1,1,1,1);
str("_MainTex");ints(4,0);floats(1,1,0,0);
ints(12,1);str("kslPalette.png");ints(0);
fs.writeFileSync("Parts/terminal.mu",file.subarray(0,o));

// PNG with 16 columns, each swatch is sampled at its centre.
function word(v){let b=Buffer.alloc(4);b.writeUInt32BE(v);return b;}
function chunk(id,data) {
    const body=Buffer.concat([Buffer.from(id),data]);
    let crc=-1;
    for(const b of body){
        crc^=b;
        for(let j=0;j<8;j++)crc=(crc>>>1)^((crc&1)?0xedb88320:0);
    }
    return Buffer.concat([word(data.length),body,word((~crc)>>>0)]);
}
const row=Buffer.alloc(1+256*3);
for(let i=0;i<256;i++)row.write(palette[i>>4]||palette[0],1+i*3,"hex");
fs.writeFileSync("Parts/kslPalette.png",Buffer.concat([
    Buffer.from("89504e470d0a1a0a","hex"),
    chunk("IHDR",Buffer.concat([word(256),word(16),Buffer.from([8,2,0,0,0])])),
    chunk("IDAT",zlib.deflateSync(Buffer.concat(Array(16).fill(row)))),
    chunk("IEND",Buffer.alloc(0))
]));
