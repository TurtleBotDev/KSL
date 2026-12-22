"""Rebuild the embedded route in overdrive/main.ts with Python, NumPy and SciPy."""
from pathlib import Path
import json
import numpy as np
from scipy.interpolate import make_interp_spline

# Spline parameter (seconds), east and north of the KSC pad
# (metres), altitude above sea level (metres).
route = np.array([
    [0,0,0,99],
    [1.493,-2,-1,99],
    [3.731,-38,-36,94],
    [7.463,-221,-194,78],
    [10.448,-362,-307,71.35],
    [11.94,-405,-342,71.97],
    [12.986,-444,-316,71.4],
    [14.352,-476,-267,71.4],
    [15.391,-539,-252.3,71.87],
    [16.322,-589,-222,71.02],
    [17.459,-646,-144.69,71.24],
    [18.452,-721,-101.31,71.24],
    [19.443,-795,-77.7,72.01],
    [20.073,-836,-77.06,72.01],
    [20.675,-876,-78.75,72.01],
    [21.577,-942,-81,73.32],
    [22.454,-983,-100,72.72],
    [23.485,-989,-142,73.05],
    [24.361,-973,-178,71.24],
    [25.12,-953,-185,70.69],
    [25.81,-934,-181,70.63],
    [26.88,-905,-163,71.65],
    [27.95,-877,-144,73.5],
    [29.21,-866,-107.1,72.45],
    [30.64,-874,-38.1,71.6],
    [31.588,-905,-20,72],
    [32.343,-946,-26.9,71.87],
    [33.1,-963,-53,72.07],
    [33.856,-943,-78,71.77],
    [34.792,-883,-82.7,72.09],
    [35.353,-836,-82.4,71.94],
    [35.914,-787,-82,72.29],
    [36.654,-739,-103,72.24],
    [37.467,-691,-136,71.99],
    [38.509,-624,-145,72.29],
    [39.661,-548,-132,72.6],
    [41.461,-335,-81,76],
    [43.061,-119,-29,80],
    [44.361,-15,-3,78.5],
    [45.431,0,0,77.3]
], dtype=float)
end_conditions = [(1, [0]*3), (2, [0]*3)]
curve = make_interp_spline(route[:,0], route[:,1:], k=5,
                           bc_type=(end_conditions, end_conditions))

target = Path(__file__).parent / "overdrive" / "main.ts"
code = target.read_text(encoding="utf-8")
start = code.index("const knots=")
end = code.index("const finish=", start)
def compact(a):
    return [int(x) if x.is_integer() else float(x) for x in a]

knots = json.dumps(compact(curve.t.round(3)),separators=(',',':'))
points = json.dumps([compact(row) for row in curve.c.round(5)],separators=(',',':')).replace('],[','],\n  [')
result = code[:start]+f"const knots={knots};\nconst points={points};\n"+code[end:]
with target.open('w', encoding='utf-8', newline='\n') as out:
    out.write(result)
