"""Generates the handbook comparison page from the rotor data below.

Run from this directory after changing the numbers or config/millwright.json:
    python gen_guide.py
"""
import json
from pathlib import Path

HERE = Path(__file__).parent
DOMAIN = "pszczolymillwrightprogression"
MOD = json.loads((HERE / "config/millwright.json").read_text(encoding="utf-8"))["SailWideModifier"]
assert MOD == json.loads((HERE / "config/millwright.json").read_text(encoding="utf-8"))["SailCenteredModifier"]
WOOD_POWER = 5 / 4 * 0.6

# name, block code, gate, sails per set, sets, linen per sail, torque, speed, extra note
def vanilla(name, code, gate, sets, linen_each, mul, sail):
    return dict(name=name, code=code, gate=gate, per=4, sets=sets, linen=linen_each, sail=sail,
                torque=sets / 4 * mul, speed=0.6, kn=int(sets / 5 * 100 * mul), size=f"Sail length {sets} blocks")

def reinforced(name, code, gate, per, sets, factor, vertical=False):
    m = MOD * factor
    return dict(name=name, code=code, gate=gate, per=per, sets=sets, linen=2,
                sail="sail assemblies of 3 wide sails" if vertical else "reinforced sails",
                torque=sets * m / 4, speed=0.6 * m, kn=int(sets * m / 5 * 100),
                size=f"Stacks {sets} blocks upward, 5x5 footprint" if vertical else f"Sail length {sets} blocks",
                vertical=vertical)

ROTORS = [
    vanilla("Wooden windmill rotor", "game:windmillrotor-wood-north", "Wood, resin and fat. No metal.", 5, 1, 1, "windmill sails"),
    reinforced("Three-sail rotor (reinforced)", "millwright:windmillrotor-three-north", "1 iron plate.", 3, 8, 0.75),
    reinforced("Four-sail rotor (reinforced)", "millwright:windmillrotor-single-north", "1 iron plate, or a wooden rotor plus 1 iron plate.", 4, 7, 1),
    reinforced("Vertical three-sail rotor (reinforced)", "millwright:windmillrotorud-three-up", "2 iron plates.", 3, 8, 1, vertical=True),
    vanilla("Metal windmill rotor", "game:windmillrotor-metal-north", "Heavy iron bracket, iron rod and hardwood beams.", 10, 2, 1.25, "large windmill sails"),
    reinforced("Six-sail rotor (reinforced)", "millwright:windmillrotor-six-north", "Upgrade of the metal rotor: metal rotor plus 1 iron plate.", 6, 6, 1.5),
    reinforced("Eight-sail rotor (reinforced)", "millwright:windmillrotor-double-north", "Upgrade of the six-sail rotor: six-sail rotor plus 1 steel plate.", 8, 5, 2),
]

def num(x):
    return f"{x:.2f}".rstrip("0").rstrip(".")

def cell(text):
    return f"<toolsmithcell>{text}</toolsmithcell>"

def row(*cells):
    assert len(cells) == 3
    return "<toolsmithrow>" + "".join(cell(c) for c in cells) + "</toolsmithrow>"

rows = [row("<strong>Rotor and what gates it</strong>", "<strong>Sails and linen to max out</strong>", "<strong>Output at full sails</strong>")]
for r in ROTORS:
    total = r["per"] * r["sets"]
    if r.get("vertical"):
        sails = f"{r['sets']} sail assemblies, one per click ({total} wide sails)"
    else:
        sails = f"{r['sets']} sets of {r['per']} {r['sail']} ({total} sails)"
    power = r["torque"] * r["speed"] / WOOD_POWER
    rows.append(row(
        f"<toolsmithitem type=\"block\" code=\"{r['code']}\"></toolsmithitem>\n<strong>{r['name']}</strong>\n{r['gate']}",
        f"{sails}\n<strong>{total * r['linen']} linen</strong>\n{r['size']}",
        f"<strong>{r['kn']} kN</strong> torque\nSpeed x{num(r['speed'] / 0.6)}\n<strong>Power x{num(power)}</strong>",
    ))

text = (
    "<a href=\"handbook://kuboczochmodpackguide-mod-millwright\">Back to Millwright</a>\n\n"
    "<font size=\"17\"><strong>Which windmill should I build?</strong></font>\n\n"
    "Rows are in progression order. Every step up costs more to unlock and gives more power. "
    "Click a rotor icon for its recipe.\n\n"
    "<strong>Torque</strong> is the kN figure shown when you look at a rotor; it decides how many machines one windmill can drive. "
    "<strong>Speed</strong> is how fast it spins at the same wind, compared with a vanilla windmill. "
    "<strong>Power</strong> is torque times speed, compared with a full wooden windmill. "
    "Gears trade speed for torque, so power is the fair way to rank them.\n\n"
    "<toolsmithtable>" + "".join(rows) + "</toolsmithtable>\n\n"
    "<strong>Sails</strong>\n"
    "<toolsmithitem type=\"item\" code=\"game:sail\"></toolsmithitem> Windmill sail: 1 linen each, wooden rotor only.\n"
    "<toolsmithitem type=\"item\" code=\"game:sail-large-oak\"></toolsmithitem> Large windmill sail: 2 linen each, metal rotor only.\n"
    "<toolsmithitem type=\"item\" code=\"millwright:sailcentered|millwright:sailangled|millwright:sailwide\"></toolsmithitem> "
    "Centered, angled and wide sails: 2 linen each, reinforced rotors only. All three give the same power, so pick by looks; "
    "angled sails need the fewest sticks. One rotor takes one sail type.\n"
    "<toolsmithitem type=\"item\" code=\"millwright:sailassembly-three-sailwide\"></toolsmithitem> "
    "Sail assembly: 3 wide sails, an axle and sticks, vertical rotor only.\n"
    "Every sail recipe makes 4 sails. A knife in the crafting grid turns a sail back into its linen.\n\n"
    "<strong>Good to know</strong>\n"
    "\u2022 Vanilla rotors lose half their power when another vanilla windmill stands closer than 1.5 times their sail length. Reinforced rotors are not affected.\n"
    "\u2022 Sails need free space to turn, one block beyond the sail tips. Blocked sails drop off the rotor.\n"
    "\u2022 Windmills need sky light and turn faster higher up.\n"
    "\u2022 The six-sail rotor gives slightly less torque than the metal rotor it is built from, but spins almost twice as fast."
)

lang = {"windmills-title": "Pszczoly \u2013 Windmill comparison", "windmills-text": text}
page = {"pageCode": DOMAIN + "-windmills", "title": DOMAIN + ":windmills-title", "text": DOMAIN + ":windmills-text", "categoryCode": "guide"}
out = HERE / "assets" / DOMAIN
(out / "lang").mkdir(parents=True, exist_ok=True)
(out / "config/handbook").mkdir(parents=True, exist_ok=True)
(out / "lang/en.json").write_text(json.dumps(lang, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
(out / "config/handbook/windmills.json").write_text(json.dumps(page, indent=2) + "\n", encoding="utf-8", newline="\n")
for r in ROTORS:
    print(f"{r['name']:40} {r['per']*r['sets']*r['linen']:3} linen  {r['kn']:3} kN  torque {num(r['torque']):5} speed x{num(r['speed']/0.6):5} power x{num(r['torque']*r['speed']/WOOD_POWER)}")
