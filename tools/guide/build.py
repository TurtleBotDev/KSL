"""Build the static KSL guide. Run from any directory after npm ci."""
from html import escape as esc
from pathlib import Path
from string import Template
import hashlib, json, re, subprocess
import markdown
from bs4 import BeautifulSoup
from pygments import highlight
from pygments.formatters import HtmlFormatter
from pygments.lexers import get_lexer_by_name

src = Path(__file__).resolve().parent
root = src.parents[1]
docs = root / 'docs'
repo = 'https://github.com/TurtleBotDev/KSL'
version = re.search(r'<Version>(.*?)</Version>', (root / 'KSL.csproj').read_text()).group(1)
download = f'{repo}/releases/download/v{version}/KSL-{version}-win64.zip'
read = lambda name: (root / name).read_text(encoding='utf-8')
api, manual = map(read, ['docs/API.md', 'docs/flight-manual.md'])
types = json.loads(subprocess.check_output(['node', str(src / 'symbols.cjs')]))
pages = []

def section(doc, heading):
    body = doc.split('## ' + heading + '\n', 1)[1].split('\n## ', 1)[0]
    return body.strip()

def slug(title):
    return re.sub('[^a-z0-9]+', '-', title.lower()).strip('-')

def page(key, title, body, modules=''):
    pages.append((group, key, title, body, modules.split()))

def render(text, key):
    html = markdown.markdown(text, extensions=['tables', 'fenced_code', 'sane_lists'])
    soup = BeautifulSoup(html, 'html.parser')
    for link in soup.select('a'):
        href = link['href']
        if href == '../experiments/TinyDrone/OVERDRIVE.md':
            link['href'] = '#drone'
        elif href.startswith('../'):
            link['href'] = repo + '/blob/main/' + href[3:]
    for img in soup.select('img'):
        img['loading'] = 'lazy'
        if not img.find_parent('a'):
            img.wrap(soup.new_tag('a', href=img['src']))
    for tag in soup.select('table'):
        tag.wrap(soup.new_tag('div', attrs={'class': 'scroll', 'tabindex': '0'}))
    for h in soup.select('h2, h3'):
        h['id'] = key + '-' + slug(h.get_text())
    for pre in soup.select('pre'):
        lang = pre.code['class'][0].replace('language-', '')
        code = pre.get_text().strip('\n')
        lines = highlight(code, get_lexer_by_name(lang), HtmlFormatter(nowrap=True)).rstrip()
        label = 'main.ts' if lang == 'ts' else 'PowerShell'
        pre.replace_with(BeautifulSoup(f'''<div class="snippet"><div class="file">
            <span><b>{'TS' if lang == 'ts' else '&gt;_'}</b>{label}</span>
            <button type="button" class="copy"><svg><use href="#copy"/></svg>Copy</button></div>
            <pre tabindex="0"><code>{lines}</code></pre></div>''','html.parser'))
    if key == 'grasshopper':
        panel = soup.select_one('.snippet')
        toggle = soup.new_tag('button', attrs={'type':'button', 'id':'expand-code','aria-expanded':'false'})
        toggle.string = 'Show full program'
        panel.select_one('.file span').insert_after(toggle)
        panel.select_one('pre')['hidden'] = ''
    return '\n'.join(line.rstrip() for line in str(soup).splitlines())

group = 'Getting started'
home = '''<div class="hero">
<div class="eyebrow">KSP 1.12.5 &nbsp; / &nbsp; Windows x64</div>
<h1>Kerbal Scripting<br>Language</h1>
</div>

Write flight software in **TypeScript**. Run it on your craft inside KSP.

[Install KSL](#install) · [First program](#first-program) · [Explore the API](#reference)

## grassHopper · Round trip

Launch, land on the VAB’s east helipad, wait three seconds and fly back.

''' + (src/'flight.html').read_text(encoding='utf-8').replace('__TRACK__',json.dumps(json.loads((src/'round-trip.json').read_text()))) + '''

[Get the round-trip program →](#grasshopper)

## The in-game editor

[![The TypeScript editor running the dashboard program](media/editor.png)](media/editor.png)

[See the dashboard source](../examples/dashboard/main.ts) · [Editor shortcuts and settings](#editor)
'''
page('overview','Overview',home)
page('install','Installation',f'''[Download KSL {version} for Windows x64]({download})

## Install the mod

1. Close KSP 1.12.5 and back up your existing programs.
2. Extract the ZIP into the KSP folder.
3. Check for `GameData/KSL/Plugins/KSL.dll`.

## Add a computer

In the VAB, attach **Control → KSL Flight Computer**. Your craft needs ElectricCharge and a command source.

[Run a first program →](#first-program)

**F8** stops the program. **X** cuts throttle. Some scripts ignite engines. Try new code in a sandbox save.''')
page('first-program','First program',section(api,'First program').split('**Open folder**')[0] + '''

[Edit in your own IDE →](#editor)''')
# Keep the teaching example in sync with the shipped flight controller.
original = read('Programs/grassHopper/main.ts')
single = original.replace('Launchpad to VAB east and back. Stop at landing ends the loop.',
    'One round trip to VAB east. Stop at landing ends the flight early.').replace(
    '        await wait.seconds(3);', '        if (landings === 2) break;\n        await wait.seconds(3);')
assert single.count('landings === 2') == 1
page('grasshopper','grassHopper', '''**Launchpad → VAB east helipad → Launchpad** · [Replay](#overview-grasshopper-round-trip)

## Before you fly

- Kerbin, level 3 VAB, clear pads, 1× physics.
- One stage, no clamps, stable legs and a powered computer.
- Throttleable liquid engines, gimbals, TWR above 1.18 and fuel for both hops.

## Run one round trip

1. Create **roundTrip**. Paste the code below into `main.ts` and save.
2. Start on the pad. Check staging. **Play roundTrip** counts down three seconds, then stages once if no throttleable engine is active.
3. Watch **To** and **Leg** in the widget.

**Stop at landing** ends the program at the next touchdown. **F8** releases control. **X** cuts throttle.

<!--ROUNDTRIP-->

<details class="more-info"><summary>How does it land?</summary>
<ul><li>Climb to 46 m above the roof.</li>
<li>Brake until horizontal error is under 1.8 m and sideways speed is below 0.65 m/s for over 0.8 seconds.</li>
<li>Land, wait three seconds and check fuel and stability.</li>
<li>Return if fuel and oxidizer each cover 115% of the last hop’s use. The return can cost more.</li></ul></details>

The [bundled grassHopper](../Programs/grassHopper/main.ts) repeats. This copy stops after two landings.'''.replace('<!--ROUNDTRIP-->','```ts\n'+single.rstrip()+'\n```'))
page('editor','Editor and files','''Use **Open folder** to edit in your preferred IDE. Each folder contains a `main.ts`.

## Files

| Action | Result |
|---|---|
| **+ Program** | Create a folder with a `main.ts` entry point. |
| **+ File** | Add a helper. Use `import { steer } from "./guidance"`. |
| **Ctrl+S** | Save the current file. |
| **Load / Unload** | Change the craft’s program list. Files stay on disk. |
| **Reload / Overwrite** | Keep the disk copy or the editor copy when changes conflict. |

External saves refresh unmodified buffers. Restart a running script to pick up changes.

## TypeScript

Keep `ksl.d.ts` and `tsconfig.json` for completions and type checks in your IDE. KSL checks syntax in game.

KSL bundles TypeScript 5.9.3 and QuickJS-NG. Import `"ksl"` or local files. Node, npm packages, the browser DOM and CLR bindings are unavailable. Only run trusted code.

## Layout

Drag the title to move. Resize from the bottom right. Zoom with Ctrl+wheel. **Widget** keeps instruments visible.

![Editor preferences](media/settings.png)

## Terminal

Try `help`, `ls`, `load Hover`, `status`, `stop` or `clear`.''')
group = 'Programming'
for key, title, name, modules, headings in [
 ('timing','Timing and physics','Timing','time wait',[('Use the actual step','Integrating over time'),('Computers on one vessel','Vessel lifetime')]),
 ('instruments','Widgets and terminal','Instruments','ui terminal',[('`ui.metric` accepts','Metric colours and input')]),
 ('telemetry','Vessel and orbit','Telemetry','vessel',[('Use `vessel.orbit`','Orbital data')]),
 ('controls','Flight controls','Controls','controls autopilot',[('This example holds','Hold a heading'),('| Command | Effect |','Control inputs')]),
 ('fuel','Fuel and tanks','Fuel','fuel',[('A positive tank position','Transferring propellant')]),
 ('aerodynamics','Aerodynamics','Aerodynamics','aero',[('For a forecast','Predict a coast'),('`aero.coast` integrates','Model limits')]),
 ('warp','Time warp','Warp','warp',[('`await warp.to(ut)`','Timed warp and cancellation')]),
 ('separation-and-radio','Separation and radio','Separation and radio','computers radio',[('For two already separate','Broadcast telemetry'),('Run this receiver','Receive a message')]),
 ('robotics','Robotics and extensions','Robotics','robotics extra',[('For electric propellers','Propellers'),('Other C# plugins','Plugin telemetry')])
]:
    body = section(api,name)
    for prefix, heading in headings:
        assert prefix in body, prefix
        body = body.replace(prefix, '## '+heading+'\n\n'+prefix,1)
    page(key,title,body,modules)
group = 'Reference'
page('reference','API reference','''Look up a field, method or return type. Select an entry for its TypeScript signature. Use the search box above to jump straight to a symbol from any page.

[View ksl.d.ts](../Programs/ksl.d.ts) · [Open the API guide on GitHub]('''+repo+'''/blob/main/docs/API.md)

<div class="filter"><input type="search" id="filter" aria-label="Filter API reference" placeholder="Filter by name or type…" autocomplete="off"><span aria-live="polite" id="count"></span></div>
''')
page('examples','Flight examples','''Try powered flights in a sandbox save. **F8** stops a script. **X** cuts throttle.

| Program | Start here |
|---|---|
| [Dashboard](../examples/dashboard/main.ts) | Read instruments without taking control. |
| [grassHopper](#grasshopper) | Shuttle to the VAB roof and back. **Play can ignite engines.** |
| [Hover](../Programs/Hover/main.ts) | Hold altitude. **Launch** fires a stage on the ground. |
| [hoverslam](../Programs/hoverslam/main.ts) | Start airborne near KSC with active engines. |
| [orbitalSlam](../Programs/orbitalSlam/main.ts) | Return from orbit. Check the [vehicle requirements](../docs/flight-manual.md#experimental-orbital-return) first. |
| [Tiny Drone](#drone) | Fly the obstacle course using the included craft. |

## Two computers

![Starship descending to a second helipad beside its booster](media/helipad.gif)

Each stage can run its own program after [separation](#separation-and-radio). The Starship landing is a demonstration video. The playable vehicle is [Tiny Drone](#drone).''')
page('drone','Tiny Drone',f'''[Watch the full flight](media/overdrive.mp4) · [Read the program](../experiments/TinyDrone/overdrive/main.ts)

![Tiny Drone flips under a bridge and powers away](media/preview.gif)

1. Install the [demo ZIP]({repo}/releases/download/v{version}/KSL-Overdrive-{version}.zip). It includes KSL.
2. In Sandbox, launch **Tiny Drone - Overdrive** unmodified at the stock, fully upgraded KSC.
3. Select **overdrive**. **Play ignites the engine after 0.6 seconds.**

Keep 1× physics. **F8** releases control. **X** cuts throttle.

[Course and setup details](../experiments/TinyDrone/OVERDRIVE.md)'''.replace('../experiments/TinyDrone/OVERDRIVE.md',repo+'/blob/main/experiments/TinyDrone/OVERDRIVE.md'))
page('troubleshooting','Troubleshooting',section(api,'Troubleshooting'))
page('build','Build from source',section(manual,'Building from source')+'''

## Documentation

The [guide generator]('''+repo+'''/tree/main/tools/guide) builds these pages from the project Markdown and the TypeScript declarations. It does not require a copy of the game.''')

# Keep every top-level export reachable from its guide and the search index.
owners = {module: (key,title) for _,key,title,_,modules in pages for module in modules}
assert set(owners) == set(types)
def reference():
    html = ''
    for name,(key,title) in owners.items():
        html += f'<section class="namespace"><h2 id="api-{name}">{name}</h2><a href="#{key}">{esc(title)} →</a>'
        for item in types[name]:
            symbol = item['name']
            summary = item['description']
            tag = 'method' if item.get('method') else 'field'
            label = symbol + ('()' if tag == 'method' else '')
            signature = esc(item['signature'])
            html += f'''<details class="symbol" id="{symbol}"><summary><code>{label}</code>
                <small>{tag}</small></summary><div><pre><code>{signature}</code></pre>
                {f"<p>{esc(summary)}</p>" if summary else ""}
                <a href="#{symbol}">Permalink</a> · <a href="#{key}">Read guide</a></div></details>'''
        html += '</section>'
    return html

def navlink(index, direction):
    if not 0 <= index < len(pages):
        return '<span></span>'
    group,key,title,_,_ = pages[index]
    return f'<a href="#{key}"><small>{direction}</small>{esc(title)}</a>'

nav = articles = current = ''
for i,(group,key,title,body,modules) in enumerate(pages):
    if current != group:
        nav += f'\n<h2>{group}</h2>\n'
        current = group
    nav += f'<a href="#{key}">{esc(title)}</a>\n'
    articles += f'<article id="{key}" data-title="{esc(title)}" data-group="{group}">\n'
    if key != 'overview':
        articles += f'<div class="eyebrow">{group}</div><h1>{esc(title)}</h1>'
    articles += render(body,key)
    if modules:
        refs = ' '.join(f'<a href="#api-{m}">{m} ↗</a>' for m in modules)
        articles += f'<aside class="related"><span>API reference</span>{refs}</aside>'
    if key == 'reference':
        articles += reference()
    articles += '<footer>' + navlink(i-1,'← Previous') + navlink(i+1,'Next →') + '</footer></article>\n'

template = Template((src/'template.html').read_text(encoding='utf-8'))
index = template.substitute(repo=repo, version=version, download=download, nav=nav, articles=articles)
for file in ['guide.js','guide.css','mark.svg']:
    digest = hashlib.sha256((docs / 'assets' / file).read_bytes()).hexdigest()[:10]
    index = index.replace('assets/' + file, 'assets/' + file + '?v=' + digest)
check = BeautifulSoup(index,'html.parser')
ids = [e['id'] for e in check.select('[id]')]
assert len(ids) == len(set(ids)), "Duplicate ID"
for a in check.select('a[href]'):
    href = a['href']
    if href.startswith('#'):
        assert href[1:] in ids, href
    elif not href.startswith('https://'):
        assert (docs / href).is_file(),href
index = '\n'.join(line.rstrip() for line in index.splitlines()) + '\n'
(docs/'index.html').write_text(index, encoding='utf-8', newline='\n')
print(f'{len(pages)} pages, {sum(map(len,types.values()))} symbols')
