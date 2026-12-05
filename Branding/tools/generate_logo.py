"""Prismstrap mark v2: same hexagon of six facets, colours ordered as one continuous spectrum
(cyan -> blue -> violet -> magenta -> pink, clockwise from the top-right facet) and shaded so the light
comes from above: the top facets are lighter, the bottom ones deeper."""
import math, os, sys

# usage: python3 generate_logo.py [output directory]   (default: ../logo)
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "logo")
LIGHT = ["#55d6ff", "#2f9dff", "#4a63ff", "#6b3dff", "#a847ff", "#ff6fa0"]
def mix(h, t):
    r, g, b = (int(h[i:i+2], 16) for i in (1, 3, 5))
    f = lambda c: round(c + (255 - c) * t)
    return "#%02x%02x%02x" % (f(r), f(g), f(b))
DARK = [mix(c, 0.22) for c in LIGHT]
TRAY = LIGHT  # same colours, thicker gaps

def facets(radius, scale, colors, classes=False):
    cx = cy = 128
    verts = [(cx + radius * math.cos(math.radians(a)), cy + radius * math.sin(math.radians(a))) for a in (-90, -30, 30, 90, 150, 210)]
    out = []
    for i in range(6):
        tri = [(cx, cy), verts[i], verts[(i + 1) % 6]]
        mx = sum(p[0] for p in tri) / 3; my = sum(p[1] for p in tri) / 3
        tri = [(mx + (x - mx) * scale, my + (y - my) * scale) for x, y in tri]
        pts = " ".join(f"{x:.1f},{y:.1f}" for x, y in tri)
        out.append(f'  <polygon points="{pts}" fill="{colors[i]}"/>\n')
    return "".join(out)

def svg(body, title):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256" role="img" aria-label="{title}">\n'
            f'  <title>{title}</title>\n{body}</svg>\n')

def write(name, content):
    open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n").write(content)

write("light.svg", svg(facets(100, 0.93, LIGHT), "Prismstrap logo, for light backgrounds"))
write("dark.svg",  svg(facets(100, 0.93, DARK),  "Prismstrap logo, for dark backgrounds"))
write("tray.svg",  svg(facets(120, 0.88, TRAY),  "Prismstrap tray icon"))
# single colour: the same six facets in currentColor, shaded with opacity (light from above)
OP = [0.95, 0.75, 0.6, 0.5, 0.7, 0.88]
mono = facets(100, 0.93, ["currentColor"] * 6)
lines = mono.splitlines(keepends=True)
mono = "".join(l.replace('fill="currentColor"', f'fill="currentColor" fill-opacity="{OP[i]}"') for i, l in enumerate(lines))
write("mono.svg", svg(mono, "Prismstrap logo, single colour"))
print("wrote light, dark, tray and mono SVGs to", os.path.abspath(OUT))
