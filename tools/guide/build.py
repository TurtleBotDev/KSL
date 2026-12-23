"""Build the static KSL guide. Run from any directory after npm ci."""
from html import escape as esc
from pathlib import Path
from string import Template
import json, re, subprocess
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
api, manual, intro = map(read, ['docs/API.md', 'docs/flight-manual.md', 'README.md'])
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
    return '\n'.join(line.rstrip() for line in str(soup).splitlines())

group = 'Getting started'
home = '''<div class="hero">
<div class="eyebrow">KSP 1.12.5 &nbsp; / &nbsp; Windows x64</div>
<h1>Kerbal Scripting<br>Language</h1>
</div>

KSL lets you program your spacecraft in **TypeScript**. Attach a flight computer, open the in-game editor and press Play. Write your own autopilot, build instruments or coordinate two vessels at separation.

[Install KSL](#install) · [Explore the API](#reference)

## Your first flight program

''' + section(intro,'Your first flight program') + '''

[Run this program on the launchpad →](#install)

## How programs work

Use `main.ts` as the entry point in each program folder. Import flight data and commands from `"ksl"`. The editor can open the same files you work on in an external IDE.

- [Read telemetry](#telemetry) to get altitude, attitude, speed and orbital data.
- [Fly a heading](#controls) with a controller that gives control back after five seconds.
- [Build a widget](#instruments) that shows live readings during flight.

## The in-game editor

[![The TypeScript editor running the dashboard program](media/editor.png)](media/editor.png)

[See the dashboard source](../examples/dashboard/main.ts) · [Editor shortcuts and settings](#editor)
'''
page('overview','Overview',home)
page('install','Installation',f'''KSL {version} runs on **Kerbal Space Program 1.12.5 for Windows x64**. The compiler and JavaScript runtime are included. You don't need Node.js to play.

[Download KSL {version} for Windows x64]({download})

## Install the mod

''' + section(intro,'Install and run your first program').replace('paste the example','paste the [altimeter example](#overview-your-first-flight-program)') + '''

## First launch

Start with the [altimeter program](#overview-your-first-flight-program). It leaves the engines and controls alone. Use [First program](#first-program) to try a button on the pad. Some bundled scripts can stage or ignite engines. Read each program before pressing Play and use a sandbox save for new controllers.

## Requirements

The computer needs a command source and ElectricCharge. Every terminal on a craft shares the same running program. While unpacked, the computer uses 0.001 EC per simulated second. After a loss of power, restore charge and start the program again. Hinges, servos and electric propeller controls require Breaking Ground.

[Having trouble?](#troubleshooting)''')
page('first-program','First program',section(api,'First program').replace('**Open folder** opens','## Project folders\n\n**Open folder** opens').replace('KSL compiles with', '## TypeScript runtime\n\nKSL compiles with'))
page('editor','Editor and files',section(manual,'Workbench').replace('Use **+ Program**','## Files and external editors\n\nUse **+ Program**').replace('Drag the KSL title','## Layout and settings\n\nDrag the KSL title').replace('Terminal commands include','![Editor preferences](media/settings.png)\n\n## Terminal commands\n\nTerminal commands include'))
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
page('examples','Flight examples','''## Read-only instruments

[Dashboard](../examples/dashboard/main.ts) shows altitude, speed and fuel without changing the controls. [Tiny Drone](#drone) is a full flight controller for its own craft.

## Launch and landing

''' + section(manual,'Landing programs').replace('**Hover**','[Hover](../Programs/Hover/main.ts)').replace('**hoverslam** (formerly ReturnToPad)','[hoverslam](../Programs/hoverslam/main.ts)').replace('**grassHopper**','[grassHopper](../Programs/grassHopper/main.ts)').split('- Both programs')[0]+'''

## Orbital return

''' + section(manual,'Experimental orbital return').split('###')[0].replace('**deorbit**','[deorbit](../Programs/deorbit/main.ts)').replace('**orbitalSlam**','[orbitalSlam](../Programs/orbitalSlam/main.ts)')+'''

## Two computers

![Starship descending to a second helipad beside its booster](media/helipad.gif)

Each stage can run its own program after [separation](#separation-and-radio). The Starship landing is a demonstration video. The playable vehicle is [Tiny Drone](#drone).''')
page('drone','Tiny Drone',read('experiments/TinyDrone/OVERDRIVE.md').split('\n',1)[1].replace('](overdrive','](../experiments/TinyDrone/overdrive').replace('## Fly the lap','![Tiny Drone flips under a bridge and powers away](media/preview.gif)\n\n## Fly the lap'))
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
