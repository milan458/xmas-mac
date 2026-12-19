import re, pathlib
here = pathlib.Path(__file__).parent
icons = here / "node_modules/lucide-static/icons"
def ic(name, size=18, sw=1.8):
    svg = (icons / f"{name}.svg").read_text()
    svg = re.sub(r'<!--.*?-->', '', svg, flags=re.S)
    svg = re.sub(r'width="24"', f'width="{size}"', svg)
    svg = re.sub(r'height="24"', f'height="{size}"', svg)
    svg = re.sub(r'stroke-width="2"', f'stroke-width="{sw}"', svg)
    svg = re.sub(r'class="[^"]*"', '', svg)
    return svg.strip()

def tile(name, icon, on=False, small=False):
    return f'<div class="tile{" on" if on else ""}{" sm" if small else ""}">{ic(icon, 17 if small else 19)}<span>{name}</span></div>'

def switch(on=True):
    return f'<div class="sw{" on" if on else ""}"><i></i></div>'

def seg(items, sel):
    return '<div class="seg">' + ''.join(f'<b class="{"sel" if i==sel else ""}">{i}</b>' for i in items) + '</div>'

def slider(label, value, pct=0.62, lo="cloud", hi="cloud-snow"):
    return f'''<div class="row"><span>{label}</span><span class="dim">{value}</span></div>
<div class="slider">{ic(lo,13)}<div class="track"><div class="fill" style="width:{pct*100}%"></div><div class="knob" style="left:{pct*100}%"></div></div>{ic(hi,13)}</div>'''

def header(sub="Christmas in 6 days"):
    return f'''<div class="row head"><span class="title">{ic("snowflake",17,2.1)} Snow</span>{switch(True)}</div><div class="cap" style="margin-top:-6px">{sub}</div>'''

def footer(extra=""):
    return f'''<div class="div"></div><div class="row foot"><span class="link">Settings…</span>{extra}<span style="flex:1"></span><span class="iconbtn">{ic("circle-arrow-down",15)}</span><span class="link">Quit</span></div>'''

def listrow(icon, title, detail="", chevron="chevron-right", open_=False):
    return f'<div class="lrow{" open" if open_ else ""}"><span class="lic">{ic(icon,15,2)}</span><span class="lt">{title}</span><span class="ld">{detail}</span>{ic(chevron,14,2)}</div>'

# ---------- current ----------
cur_tiles = [("Tree","tree-pine",True),("Gift","gift",True),("Campfire","flame"),("Lights","lightbulb",True),("Santa","moon-star"),
 ("Stockings","sparkles"),("Surprise","calendar"),("Sound","volume-2"),("Ornaments","star"),("Call Santa","bell"),
 ("Snowball","circle"),("Snowman","person-standing"),("Clear","circle-x"),("Fox","rabbit"),("Music","music"),
 ("Plough","truck"),("Bury","layers"),("Frost","snowflake"),
 ("Drive","car"),("Ginger","footprints"),("Fight","swords"),("Show","music-2"),("Rink","drama")]
grid = ''.join(tile(n,i,o if len(t)>2 else False,small=True) for t in cur_tiles for (n,i,*o) in [t] for o in [(t[2] if len(t)>2 else False)])
current = f'''
{header()}
{seg(["Snow","Rain","Live","Seasons"],"Snow")}
{slider("Snowfall","Steady")}
<div class="row checks"><span class="cb on"></span>Fog <span class="cb"></span>Thunder<span style="flex:1"></span><span class="link">Presets ▾</span></div>
<div class="div"></div>
<div class="row"><span>Pile on windows</span>{switch(True)}</div>
<div class="row"><span>Snow behind windows</span>{switch(False)}</div>
<div class="row"><span>Show in screen recordings<br><em class="cap">Turn off to keep snow out of screenshots and screen sharing.</em></span>{switch(True)}</div>
<div class="row"><span>Wallpaper</span><span class="pop">Your own ▾</span></div>
<div class="div"></div>
<div class="row"><span class="link">{ic("timer",14)} Focus timer</span><span class="pop">25 min ▾</span></div>
<div class="div"></div>
<div class="sect">Decorations</div>
<div class="grid5">{grid}</div>
<div class="row"><span class="link small">Open SkyDrift</span><span class="link small">{ic("gift",12)} Gift SkyDrift to a friend</span></div>
{footer('<span class="link">Copy Diagnostics</span>')}
'''

# ---------- A: favourites ----------
fav = [("Tree","tree-pine",True),("Lights","lightbulb",True),("Santa","moon-star"),("Music","music"),
       ("Snowman","person-standing"),("Fight","swords"),("Fox","rabbit"),("Plough","truck")]
A = f'''
{header()}
{seg(["Snow","Rain","Live","Seasons"],"Snow")}
{slider("Snowfall","Steady")}
<div class="div"></div>
<div class="row"><span class="sect" style="margin:0">Favourites</span><span class="link small">Edit</span></div>
<div class="grid4">{''.join(tile(n,i,*o) for n,i,*o in fav)}</div>
<div class="btnrow"><div class="wide">{ic("star",15)}Decorations…</div><div class="wide">{ic("layout-grid",15)}All toys…</div></div>
{footer()}
'''

# ---------- B: tabs ----------
play = [("Snowman","person-standing"),("Snowball","circle"),("Fight","swords"),("Fox","rabbit"),
        ("Santa","bell"),("Yeti","axe"),("Raccoon","squirrel"),("Ginger","footprints"),
        ("Plough","truck"),("Drive","car"),("Bury","layers"),("Frost","snowflake")]
B = f'''
{header()}
<div class="tabs"><b>{ic("cloud-snow",14)}Weather</b><b>{ic("tree-pine",14)}Decorate</b><b class="sel">{ic("swords",14)}Play</b></div>
<div class="grid4">{''.join(tile(n,i) for n,i in play)}</div>
<div class="row"><span class="link small">{ic("circle-x",12)} Clear snowballs</span><span class="cap">Hold Control and flick to throw</span></div>
{footer()}
'''
B_weather = f'''
{header()}
<div class="tabs"><b class="sel">{ic("cloud-snow",14)}Weather</b><b>{ic("tree-pine",14)}Decorate</b><b>{ic("swords",14)}Play</b></div>
{seg(["Snow","Rain","Live","Seasons"],"Snow")}
{slider("Snowfall","Steady")}
<div class="row checks"><span class="cb on"></span>Fog <span class="cb"></span>Thunder<span style="flex:1"></span><span class="link">Presets ▾</span></div>
<div class="row"><span>Pile on windows</span>{switch(True)}</div>
<div class="row"><span>Wallpaper</span><span class="pop">Your own ▾</span></div>
{footer()}
'''

# ---------- C: list that folds ----------
C = f'''
{header()}
{slider("Snowfall","Steady")}
<div class="div"></div>
{listrow("cloud-snow","Weather","Snow, fog")}
{listrow("tree-pine","Decorations","Tree, gift, lights")}
{listrow("swords","Play","", "chevron-down", True)}
<div class="grid4 inset">{''.join(tile(n,i,small=True) for n,i in play[:8])}</div>
{listrow("music","Sound and music","Off")}
{listrow("timer","Focus timer","")}
{listrow("image","Wallpaper","Your own")}
{footer()}
'''

# ---------- D: minimal ----------
dots = [("Tree","tree-pine",True),("Lights","lightbulb",True),("Snowman","person-standing",False),("Santa","bell",False),("Fight","swords",False),("More","ellipsis",False)]
D = f'''
{header()}
{slider("Snowfall","Steady")}
<div class="dots">{''.join(f'<div class="dot{" on" if o else ""}"><div>{ic(i,20)}</div><span>{n}</span></div>' for n,i,o in dots)}</div>
<div class="div"></div>
<div class="mrow"><span>Open SkyDrift</span><kbd>⌘O</kbd></div>
<div class="mrow"><span>Settings…</span><kbd>⌘,</kbd></div>
<div class="mrow"><span>Quit</span><kbd>⌘Q</kbd></div>
'''

def panel(label, title, note, body, h=None):
    return f'''<section><div class="label"><b>{label}</b> {title}</div><div class="note">{note}</div>
<div class="panel">{body}</div></section>'''

css = (here/"style.css").read_text()
html = f'''<!doctype html><html><head><meta charset="utf-8"><style>{css}</style></head><body>
<div class="menubar"><span class="apple"></span><b>Finder</b><span>File</span><span>Edit</span><span>View</span><span style="flex:1"></span>{ic("snowflake",15,2.2)}<span>Sat 19 Dec 09:41</span></div>
<div class="wrap">
{panel("Now","The current menu","Everything in one panel, 23 toy buttons.", current)}
{panel("A","Favourites","Snow, snowfall and eight toys you pick. The rest opens in the toolbar or the main window.", A)}
{panel("B","Three tabs","Weather, Decorate and Play. Each tab is short; the panel keeps one height.", B)}
{panel("B","…its Weather tab","The window and wallpaper settings live here.", B_weather)}
{panel("C","Folding list","Like Control Center: one section open at a time.", C)}
{panel("D","Smallest","Snow, snowfall, five favourites and a More button. Everything else in the app.", D)}
</div></body></html>'''
(here/"menu-mocks.html").write_text(html)
