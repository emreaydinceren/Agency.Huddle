"""Build margin-room.svg, the README's example Room, as one self-contained SVG (avatars embedded).

Run: python margin-room.py margin-room.svg   (needs Pillow; reads avatars from src/Huddle.App/AvatarLibrary)
Edit MESSAGES or OPTIONS to change the scene, then run it again rather than editing the SVG."""
import base64, io, sys
from pathlib import Path
from html import escape
from PIL import Image

LIB = Path(__file__).resolve().parents[3] / "src" / "Huddle.App" / "AvatarLibrary"
OUT = sys.argv[1]

AGENTS = {
    "Omar": ("CFO", "pixel-avatar_tan_m_15.png", "cfo"),
    "Maya": ("CMO", "pixel-avatar_fair_f_17.png", "cmo"),
    "Lex": ("Legal", "pixel-avatar_fair_f_12.png", "legal"),
}

def avatar_uri(file):
    im = Image.open(LIB / file).convert("RGBA").resize((96, 96), Image.LANCZOS)
    buf = io.BytesIO()
    im.save(buf, "PNG", optimize=True)
    return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()

# Each message: (speaker, [lines]); a line is a list of (text, kind) runs; kind in {"", "mention", "strong"}.
def L(*runs):
    return [r if isinstance(r, tuple) else (r, "") for r in runs]

M = lambda name: ("@" + name, "mention")

MESSAGES = [
    ("You", [L(M("Omar"), " ", M("Maya"), " ", M("Lex"), " Why did our margin drop last quarter?")]),
    ("divider", "Each answers before seeing the others"),
    ("Omar", [L("Food costs are up 9% and ad spend is up 40%."),
              L(("We should raise prices now.", "strong"))]),
    ("Maya", [L("The extra ad spend was three trials that didn't pay off. They've ended."),
              L(("Don't touch prices:", "strong"), " our diners are price-sensitive. Even 5% loses tables.")]),
    ("Lex", [L("Our ads quote menu prices for four more weeks."),
             L(("No price rise before then.", "strong"))]),
    ("You", [L(M("Omar"), " So what are my options?")]),
    ("Omar", [L(M("Maya"), " Which dishes would diners notice going up?")]),
    ("Maya", [L(M("Omar"), " The burger, and fish and chips. Half our orders, and on every ad.")]),
    ("Omar", "OPTIONS"),
    ("You", [L("Option 3.")]),
]

OPTIONS = [
    ("1", "Raise everything 5% in four weeks.", "Margin back, some diners lost.", False),
    ("2", "Hold prices and change suppliers.", "Slower, and it recovers less.", False),
    ("3", "In four weeks, raise everything but the burger and fish and chips.",
     "Most of the margin back, and the prices people know stay put.", True),
]

W = 680
TX = 74          # text x
AX = 22          # avatar x
AV = 38          # avatar size
LINE = 22
parts = []
y = 76

def runs_svg(runs):
    out = []
    for text, kind in runs:
        t = escape(text, quote=False)
        if kind == "mention":
            out.append(f'<tspan class="mention">{t}</tspan>')
        elif kind == "strong":
            out.append(f'<tspan class="strong">{t}</tspan>')
        else:
            out.append(t)
    return "".join(out)

def header_line(speaker, top):
    if speaker == "You":
        parts.append(f'<circle class="me" cx="{AX + AV/2}" cy="{top + AV/2}" r="{AV/2}"/>')
        parts.append(f'<text class="me-ink initials" x="{AX + AV/2}" y="{top + AV/2 + 5}" text-anchor="middle">You</text>')
        parts.append(f'<text class="name ink" x="{TX}" y="{top + 15}">You</text>')
        return
    title, _, cls = AGENTS[speaker]
    parts.append(f'<use href="#av-{speaker}" x="{AX}" y="{top}" width="{AV}" height="{AV}"/>')
    parts.append(f'<text class="name ink" x="{TX}" y="{top + 15}">{speaker}</text>')
    nx = TX + 9.2 * len(speaker) + 10
    cw = 9 * len(title) + 16
    parts.append(f'<rect class="role {cls}" x="{nx}" y="{top + 1}" width="{cw}" height="19" rx="9.5"/>')
    parts.append(f'<text class="roletext {cls}-ink" x="{nx + cw/2}" y="{top + 15}" text-anchor="middle">{title}</text>')

for speaker, body in MESSAGES:
    if speaker == "divider":
        parts.append(f'<line class="rule" x1="{TX}" y1="{y + 2}" x2="{W - 24}" y2="{y + 2}" stroke-dasharray="3 4"/>')
        tw = 7.0 * len(body) + 20
        parts.append(f'<rect class="frame-fill" x="{TX + 12}" y="{y - 9}" width="{tw}" height="20"/>')
        parts.append(f'<text class="meta muted" x="{TX + 22}" y="{y + 6}">{escape(body)}</text>')
        y += 30
        continue
    top = y
    header_line(speaker, top)
    ty = top + 15 + LINE + 2
    if body == "OPTIONS":
        parts.append(f'<text class="ink" x="{TX}" y="{ty}">Three options:</text>')
        ty += 10
        for num, line1, line2, picked in OPTIONS:
            bh = 50
            cls = "opt picked" if picked else "opt"
            parts.append(f'<rect class="{cls}" x="{TX}" y="{ty}" width="{W - TX - 24}" height="{bh}" rx="8"/>')
            parts.append(f'<circle class="{"numbg-picked" if picked else "numbg"}" cx="{TX + 20}" cy="{ty + bh/2}" r="11"/>')
            parts.append(f'<text class="{"num-picked" if picked else "num"}" x="{TX + 20}" y="{ty + bh/2 + 5}" text-anchor="middle">{num}</text>')
            parts.append(f'<text class="ink {"strong" if picked else ""}" x="{TX + 42}" y="{ty + 21}">{escape(line1)}</text>')
            parts.append(f'<text class="meta muted" x="{TX + 42}" y="{ty + 40}">{escape(line2)}</text>')
            ty += bh + 8
        y = ty + 10
        continue
    for i, line in enumerate(body):
        parts.append(f'<text class="ink" x="{TX}" y="{ty + i * LINE}">{runs_svg(line)}</text>')
    y = ty + (len(body) - 1) * LINE + 24

H = int(y + 10)

def plain(body):
    return "".join(t for line in body for t, _ in line)

desc = []
for s, b in MESSAGES:
    if s == "divider":
        continue
    if b == "OPTIONS":
        desc.append("Omar, CFO: Three options. " + " ".join(f"{n}. {a} {c}" for n, a, c, _ in OPTIONS))
    else:
        role = f", {AGENTS[s][0]}" if s in AGENTS else ""
        desc.append(f"{s}{role}: {plain(b)}")
desc_text = escape("An example Huddle Room at a restaurant, with You, Omar the CFO, Maya the CMO and Lex from Legal. " + " ".join(desc))

defs = "\n".join(
    f'    <symbol id="av-{n}" viewBox="0 0 38 38"><clipPath id="clip-{n}"><circle cx="19" cy="19" r="19"/></clipPath>'
    f'<circle class="avbg" cx="19" cy="19" r="19"/>'
    f'<image href="{avatar_uri(f)}" x="0" y="0" width="38" height="38" clip-path="url(#clip-{n})"/></symbol>'
    for n, (_, f, _) in AGENTS.items())

# Header: room title, Example pill, member avatars.
hdr = [
    f'<text class="title ink" x="22" y="38">Margins</text>',
    f'<rect class="pill" x="112" y="22" width="78" height="22" rx="11"/>',
    f'<text class="pilltext muted" x="151" y="37" text-anchor="middle">EXAMPLE</text>',
]
mx = W - 24 - 4 * 30
for n in AGENTS:
    hdr.append(f'<use href="#av-{n}" x="{mx}" y="15" width="30" height="30"/>')
    mx += 30
hdr.append(f'<circle class="me ring" cx="{mx + 15}" cy="30" r="15"/>')
hdr.append(f'<text class="me-ink" x="{mx + 15}" y="34" text-anchor="middle" font-size="10" font-weight="700">You</text>')
hdr.append(f'<line class="rule" x1="1" y1="58" x2="{W - 1}" y2="58"/>')

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" role="img" aria-labelledby="t d">
  <title id="t">Example Room: why did our margin drop?</title>
  <desc id="d">{desc_text}</desc>
  <style>
    .frame {{ fill: #FBFAF6; stroke: #D9D4C7; }}
    .frame-fill {{ fill: #FBFAF6; }}
    .rule {{ stroke: #D9D4C7; }}
    .ink {{ fill: #1F2A2E; }}
    .muted {{ fill: #666D70; }}
    .mention {{ fill: #2F5D8A; font-weight: 600; }}
    .strong {{ font-weight: 700; }}
    .pill {{ fill: none; stroke: #9AA1A3; }}
    .avbg {{ fill: #E9E5DA; }}
    .me {{ fill: #F2C6A0; }} .me-ink {{ fill: #6B3A12; }}
    .ring {{ stroke: #FBFAF6; stroke-width: 2; }}
    .cfo {{ fill: #DCEFE2; }} .cfo-ink {{ fill: #1E5B34; }}
    .cmo {{ fill: #F8DDE6; }} .cmo-ink {{ fill: #8A2148; }}
    .legal {{ fill: #DDE6F5; }} .legal-ink {{ fill: #23457E; }}
    .opt {{ fill: #F3F1EA; stroke: #E0DBCD; }}
    .opt.picked {{ fill: #EAF4EC; stroke: #6FAF83; stroke-width: 1.5; }}
    .numbg {{ fill: #E0DBCD; }} .num {{ fill: #1F2A2E; }}
    .numbg-picked {{ fill: #2F7A4B; }} .num-picked {{ fill: #FFFFFF; }}
    text {{ font-family: -apple-system, "Segoe UI", Roboto, Helvetica, Arial, sans-serif; font-size: 15px; }}
    .name {{ font-size: 15px; font-weight: 700; }}
    .meta {{ font-size: 13px; }}
    .title {{ font-size: 19px; font-weight: 700; }}
    .initials {{ font-size: 12px; font-weight: 700; }}
    .roletext {{ font-size: 12px; font-weight: 700; letter-spacing: 0.5px; }}
    .num, .num-picked {{ font-size: 13px; font-weight: 700; }}
    .pilltext {{ font-size: 11px; font-weight: 700; letter-spacing: 1px; }}
    @media (prefers-color-scheme: dark) {{
      .frame {{ fill: #111A2E; stroke: #2A3654; }}
      .frame-fill {{ fill: #111A2E; }}
      .rule {{ stroke: #2A3654; }}
      .ink {{ fill: #E6EAF2; }}
      .muted {{ fill: #94A0B8; }}
      .mention {{ fill: #A9C1FF; }}
      .pill {{ stroke: #5A6684; }}
      .avbg {{ fill: #1B2742; }}
      .me {{ fill: #6B3A12; }} .me-ink {{ fill: #FFD9B5; }}
      .ring {{ stroke: #111A2E; }}
      .cfo {{ fill: #173D27; }} .cfo-ink {{ fill: #A8E3BD; }}
      .cmo {{ fill: #4A1A2D; }} .cmo-ink {{ fill: #F7B9CF; }}
      .legal {{ fill: #1B2D52; }} .legal-ink {{ fill: #B9CEF5; }}
      .opt {{ fill: #16213A; stroke: #2A3654; }}
      .opt.picked {{ fill: #132E22; stroke: #3F9A63; }}
      .numbg {{ fill: #2A3654; }} .num {{ fill: #E6EAF2; }}
      .numbg-picked {{ fill: #3F9A63; }} .num-picked {{ fill: #0B1424; }}
    }}
  </style>
  <defs>
{defs}
  </defs>

  <rect class="frame" x="1" y="1" width="{W - 2}" height="{H - 2}" rx="10" stroke-width="1"/>
  {"".join(chr(10) + "  " + h for h in hdr)}
  {"".join(chr(10) + "  " + p for p in parts)}
</svg>
'''
open(OUT, "w", encoding="utf-8", newline="\r\n").write(svg)  # the repo checks for CRLF
print(OUT, len(svg), "bytes,", H, "px tall")
