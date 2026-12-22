"""Compare a rendered screen with its HTML design mock, element by element.

Both sides export the same flat list: kind, text, bounds relative to the card,
hatch, font weight, border width and corner radii. A drop shadow is compared as drawn: how much
darker it makes the spec's probe points on a screenshot. Colours are not compared.

  export-mock  <mock.html> <spec.json> <out-dir>   read the mock in headless Edge (needs Pillow)
  compare      <spec.json> <mock-dir> <app-dir> <report.md> [--head SHA] [--tree SHA]

The app side is written by the UiSmoke design-parity test into <app-dir>.
"""
from __future__ import annotations

import argparse
import difflib
import html
import json
import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path

TOLERANCE = 2.0
# Grey levels out of 255.
SHADOW_TOLERANCE = 6
# Luminance of the shadow colour. A shadow darkens in proportion to how much lighter the surface is.
SHADOW_INK = 26
# Where the screenshot run pins the card.
CARD_AT = 21


def edge_path() -> str:
    candidates = [os.environ.get("NFC_DESIGN_PARITY_EDGE")]
    for root in (os.environ.get("ProgramFiles(x86)"), os.environ.get("ProgramFiles")):
        if root:
            candidates.append(str(Path(root) / "Microsoft/Edge/Application/msedge.exe"))
    for candidate in candidates:
        if candidate and Path(candidate).is_file():
            return candidate
    sys.exit("Microsoft Edge was not found. Set NFC_DESIGN_PARITY_EDGE to its executable.")


def screenshot(edge: str, temp: str, source: str, style: str, fragment: str):
    from PIL import Image

    pin = ("*,*::before,*::after{animation:none!important;transition:none!important}"
           "html,body{overflow:hidden!important}"
           f".card{{position:fixed!important;left:{CARD_AT}px!important;top:{CARD_AT}px!important;"
           "width:430px!important;box-sizing:border-box!important;margin:0!important;z-index:99999!important}")
    file = Path(temp) / "shot.html"
    file.write_text(source.replace("</body>", "<style>" + pin + style + "</style></body>"), encoding="utf-8")
    shot = Path(temp) / "shot.png"
    subprocess.run(
        [edge, "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
         "--window-size=900,2000", "--force-prefers-reduced-motion", f"--user-data-dir={Path(temp) / 'profile'}",
         "--virtual-time-budget=3000", f"--screenshot={shot}", f"{file.as_uri()}#{fragment}"],
        check=True, capture_output=True, timeout=120)
    with Image.open(shot) as image:
        return image.convert("RGB")


def measure_shadows(data: list[dict], spec: dict, edge: str, temp: str, source: str, fragment: str) -> None:
    shadowed = [element for element in data if element.pop("shadowed", False)]
    if not shadowed:
        return
    on = screenshot(edge, temp, source, "", fragment)
    off = screenshot(edge, temp, source, spec["mockShadowsOff"], fragment)
    for element in shadowed:
        x, y, width, height = element["bounds"]
        depth, under = [], []
        for fx, fy, dx, dy in spec["shadowProbes"][element["kind"]]:
            at = (int(CARD_AT + x + width * fx + dx), int(CARD_AT + y + height * fy + dy))
            depth.append(round((sum(off.getpixel(at)) - sum(on.getpixel(at))) / 3))
            under.append(round(sum(off.getpixel(at)) / 3))
        element["depth"] = depth
        element["under"] = under


def write_mock(out: Path, states: dict[str, dict[str, list[dict]]]) -> None:
    """Store the light arrays once, with indexed replacements for dark elements."""
    shared = {state: themes["light"] for state, themes in states.items()}
    dark = {
        state: {str(index): element
                for index, (base, element) in enumerate(zip(themes["light"], themes["dark"], strict=True))
                if base != element}
        for state, themes in states.items()
    }
    for name, data in (("shared", shared), ("dark", dark)):
        (out / f"{name}.json").write_text(
            json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")


def read_mock(folder: Path, state: str, theme: str) -> list[dict] | None:
    shared, dark = folder / "shared.json", folder / "dark.json"
    if not shared.is_file() or (theme == "dark" and not dark.is_file()):
        return None
    elements = json.loads(shared.read_text(encoding="utf-8")).get(state)
    if theme == "dark" and elements is not None:
        changes = json.loads(dark.read_text(encoding="utf-8")).get(state)
        if changes is None:
            return None
        elements = [changes.get(str(index), element) for index, element in enumerate(elements)]
    return elements


def export_mock(args: argparse.Namespace) -> None:
    spec = json.loads(Path(args.spec).read_text(encoding="utf-8"))
    script = (Path(args.spec).parent / spec["mockExporter"]).read_text(encoding="utf-8")
    source = Path(args.mock).read_text(encoding="utf-8")
    page = source.replace("</body>", "<script>" + script + "</script></body>")
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    edge = edge_path()
    states = {}
    with tempfile.TemporaryDirectory(prefix="design-parity-") as temp:
        file = Path(temp) / "mock.html"
        file.write_text(page, encoding="utf-8")
        for state in spec["states"]:
            for theme in spec["themes"]:
                url = f"{file.as_uri()}#{state['mockHash']}&t={theme}"
                dom = subprocess.run(
                    [edge, "--headless", "--disable-gpu", "--hide-scrollbars",
                     "--force-device-scale-factor=1", "--window-size=900,3200",
                     "--force-prefers-reduced-motion",
                     f"--user-data-dir={Path(temp) / 'profile'}",
                     "--virtual-time-budget=3000", "--dump-dom", url],
                    check=True, capture_output=True, timeout=120).stdout.decode("utf-8")
                found = re.search(r'<pre id="design-parity">(.*?)</pre>', dom, re.S)
                if not found:
                    sys.exit(f"The mock exporter produced nothing for {state['name']}-{theme}.")
                data = json.loads(html.unescape(found.group(1)))
                measure_shadows(data, spec, edge, temp, source, f"{state['mockHash']}&t={theme}")
                states.setdefault(state["name"], {})[theme] = data
                print(f"{state['name']}-{theme}: {len(data)} elements")
    write_mock(out, states)


def describe(element: dict) -> str:
    text = element.get("text")
    return element["kind"] + (f" \"{text}\"" if text else "")


def compare_pair(mock: dict, app: dict) -> tuple[list[str], list[str]]:
    wrong: list[str] = []
    unmeasured: list[str] = []
    for key in sorted((set(mock) | set(app)) - {"kind", "under"}):
        if key not in mock or key not in app or mock[key] is None or app[key] is None:
            side = "mock" if mock.get(key) is None else "app"
            unmeasured.append(f"{describe(mock)}: {key} has no value on the {side} side")
            continue
        expected, actual = mock[key], app[key]
        if key in ("bounds", "radius"):
            tolerance = TOLERANCE if key == "bounds" else 0.6
            if len(expected) != len(actual) or any(
                    abs(a - b) > tolerance for a, b in zip(expected, actual)):
                wrong.append(f"{describe(mock)}: {key} mock {fmt(expected)} app {fmt(actual)}")
        elif key == "depth":
            actual = depth_on(mock, app)
            if len(expected) != len(actual) or any(
                    abs(a - b) > SHADOW_TOLERANCE for a, b in zip(expected, actual)):
                wrong.append(f"{describe(mock)}: shadow depth mock {expected} app {actual}")
        elif key == "border":
            if abs(expected - actual) > 0.25:
                wrong.append(f"{describe(mock)}: border mock {expected:g} app {actual:g}")
        elif expected != actual:
            wrong.append(f"{describe(mock)}: {key} mock {expected!r} app {actual!r}")
    return wrong, unmeasured


def depth_on(mock: dict, app: dict) -> list[int]:
    """The app's shadow depth, carried over to the mock's surface colour at each probe."""
    return [round(depth * (there - SHADOW_INK) / (here - SHADOW_INK)) if min(here, there) > 2 * SHADOW_INK else depth
            for depth, here, there in zip(app["depth"], app["under"], mock["under"])]


def fmt(values: list[float]) -> str:
    return "[" + ", ".join(f"{value:.1f}" for value in values) + "]"


def compare_state(mock: list[dict], app: list[dict]) -> tuple[list[str], list[str]]:
    wrong: list[str] = []
    unmeasured: list[str] = []
    matcher = difflib.SequenceMatcher(
        a=[e["kind"] for e in mock], b=[e["kind"] for e in app], autojunk=False)
    for op, i1, i2, j1, j2 in matcher.get_opcodes():
        paired = min(i2 - i1, j2 - j1) if op in ("equal", "replace") else 0
        if op == "replace":
            paired = 0
        for offset in range(paired):
            a, b = compare_pair(mock[i1 + offset], app[j1 + offset])
            wrong += a
            unmeasured += b
        wrong += [f"missing in app: {describe(e)} at {fmt(e['bounds'])}" for e in mock[i1 + paired:i2]]
        wrong += [f"extra in app: {describe(e)} at {fmt(e['bounds'])}" for e in app[j1 + paired:j2]]
    return wrong, unmeasured


def compare(args: argparse.Namespace) -> None:
    spec = json.loads(Path(args.spec).read_text(encoding="utf-8"))
    sections: list[str] = []
    total_wrong = total_unmeasured = 0
    for state in spec["states"]:
        for theme in spec["themes"]:
            name = f"{state['name']}-{theme}"
            sides = []
            absent = []
            for label, folder in (("mock", args.mock_dir), ("app", args.app_dir)):
                path = Path(folder) / f"{name}.json"
                data = (read_mock(Path(folder), state["name"], theme) if label == "mock" else
                        json.loads(path.read_text(encoding="utf-8")) if path.is_file() else None)
                if data is not None:
                    sides.append(data)
                else:
                    absent.append(label)
            if absent:
                wrong, unmeasured = [], [f"whole state: no {' or '.join(absent)} export"]
                count = 0
            else:
                wrong, unmeasured = compare_state(sides[0], sides[1])
                count = len(sides[0])
            total_wrong += len(wrong)
            total_unmeasured += len(unmeasured)
            lines = [f"## {name}：不一致 {len(wrong)}、未量 {len(unmeasured)}（mock 元素 {count} 個）", ""]
            lines += [f"- {item}" for item in wrong]
            lines += [f"- 未量：{item}" for item in unmeasured]
            sections.append("\n".join(lines).rstrip() + "\n")
    header = [
        f"不一致 {total_wrong} 項、未量 {total_unmeasured} 項",
        f"head: {args.head}",
        f"design: {spec['design']}",
        f"data: {spec['data']}",
        "second-look: pending",
        "exceptions: 0",
        f"tree: {args.tree}",
        "",
    ]
    Path(args.report).write_text("\n".join(header) + "\n" + "\n".join(sections), encoding="utf-8")
    print(header[0])


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(required=True)
    mock = commands.add_parser("export-mock")
    mock.add_argument("mock")
    mock.add_argument("spec")
    mock.add_argument("out")
    mock.set_defaults(run=export_mock)
    check = commands.add_parser("compare")
    check.add_argument("spec")
    check.add_argument("mock_dir")
    check.add_argument("app_dir")
    check.add_argument("report")
    check.add_argument("--head", default="unknown")
    check.add_argument("--tree", default="unknown")
    check.set_defaults(run=compare)
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()
