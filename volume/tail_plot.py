"""Render the 240-step cost profile from complete captures, with a shared zero baseline."""
from pathlib import Path
from statistics import median
from gpu_report import read_capture


def series(paths):
    rows = [sample for path in paths for sample in read_capture(Path(path))]
    return [median(r[2] for r in rows[i::240]) for i in range(240)]


def render(before, after):
    ceiling = int(max(before + after)) + 1
    def y(value):
        return 242 - 184 * value / ceiling

    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 840 314">',
           '<title>Median GPU milliseconds at each step of the 240 step orbit</title>',
           '<rect width="840" height="314" rx="14" fill="#091624"/>',
           '<g fill="#e1efff" font-family="monospace" font-size="15">',
           '<text x="54" y="32">KERR / D3D12    GPU ms by orbit step</text>',
           '<text x="530" y="32" fill="#ffb965">● Prior</text>',
           '<text x="666" y="32" fill="#68e1de">● Candidate</text>',
           '<rect x="429" y="58" width="372" height="184" fill="#122840"/>']
    for tick in range(ceiling + 1):
        row = y(tick)
        svg.append(f'<path d="M56 {row}H801" stroke="#28425a"/><text x="30" y="{row+5}">{tick}</text>')
    for i in (0, 40, 80, 120, 160, 200, 239):
        svg.append(f'<text text-anchor="middle" x="{56+i*745/239}" y="265">{i}</text>')
    for values, color in [(before, "#ffb965"), (after, "#68e1de")]:
        points = " ".join(f"{56+i*745/239:.1f},{y(v):.2f}" for i, v in enumerate(values))
        svg.append(f'<polyline points="{points}" stroke="{color}" stroke-width="2.4" fill="none"/>')
    svg.append('<text x="56" y="296">GTX 1660 SUPER  /  1080p  /  shaded region = second half</text></g></svg>')
    return "\n".join(svg)


if __name__ == "__main__":
    for old, new, name in [("prior","lean","orbit"), ("batchPrior","batchLean","batch")]:
        baseline, candidate = [series([f"tail/{key}{i}.csv" for i in "ABCD"]) for key in (old,new)]
        Path(f"{name}-cost.svg").write_text(render(baseline, candidate) + "\n", encoding="utf-8")
