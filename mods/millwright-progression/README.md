# Pszczoly Millwright Progression 1.0.0

Rebalances [Millwright](https://mods.vintagestory.at/millwright)'s reinforced windmill rotors so
their cost and power follow the pack's progression. Recipes are changed by this content mod;
power is changed by a companion Millwright config, and a handbook page compares all windmills.

Baseline: Millwright 1.3.5, Vintage Story 1.22.7.

## Why

Millwright predates the 1.22 metal windmill rotor. Out of the box every reinforced rotor costs
one iron plate, and even the cheapest ones outperform the vanilla metal rotor, which needs a
heavy bracket, a rod and hardwood beams.

## Recipes

Hammer and chisel are needed for all of them; the eight-sail rotor also needs a saw.

| Reinforced rotor | Recipe | Change |
|---|---|---|
| Three-sail | 1 log + resin + fat + 1 iron plate | Unchanged |
| Four-sail | Wooden vanilla rotor + 1 iron plate, or 2 logs + resin + fat + 1 iron plate | Upgrade no longer accepts the metal rotor |
| Vertical three-sail | 1 log + resin + fat + 2 iron plates | Unchanged |
| Six-sail | Vanilla metal rotor + 1 log + resin + fat + 1 iron plate | Now needs the metal rotor |
| Eight-sail | Six-sail rotor + 1 log + resin + 1 steel plate | Now needs the six-sail rotor and steel |

The old eight-sail recipes (from a four-sail rotor, or from any vanilla rotor) are disabled.
Rotors that are already crafted or placed are not affected.

## Power config

[`config/millwright.json`](config/millwright.json) lowers the three sail power modifiers from
2.0 to 1.25. Sail types stay equal, so centered, angled and wide remain a cosmetic choice.
Power is torque × top speed; rows are in gating order.

| Rotor | Linen to max | Torque | Top speed | Power | Tooltip |
|---|---|---|---|---|---|
| Vanilla wooden | 20 | 1.25 | 0.6 | 0.75 | 100 kN |
| Three-sail | 48 | 1.88 | 0.56 | 1.05 | 150 kN |
| Four-sail | 56 | 2.19 | 0.75 | 1.64 | 175 kN |
| Vertical three-sail | 48 | 2.5 | 0.75 | 1.88 | 200 kN |
| Vanilla metal | 80 | 3.13 | 0.6 | 1.88 | 250 kN |
| Six-sail | 72 | 2.81 | 1.13 | 3.16 | 225 kN |
| Eight-sail | 80 | 3.13 | 1.5 | 4.69 | 250 kN |

Millwright's per-rotor multipliers are hardcoded, so the ratios between its rotors cannot be
changed, only scaled together. The numbers are derived from Millwright's published 1.3.3 source
and the vanilla 1.22 rotor code; the installed 1.3.5 build was not decompiled.

The config is not installed by the mod ZIP. Copy it to
`<VintagestoryData>/ModConfig/millwright.json` on the server (and ship it with the pack config),
then restart.

## Handbook page

The mod adds a handbook guide page, **Pszczoly – Windmill comparison**, with a table of all
seven rotors: what gates each one, sails and linen to max it out, and torque, speed and power.
It uses the `toolsmithtable` and `toolsmithitem` handbook tags from the Modpack Guide's client
DLL, so the table only renders with Kuboczoch Modpack Guide 1.4.0 or later installed. It links
back to the guide's Millwright page; the guide does not link to it yet.

The page text is generated: edit the rotor data in [`gen_guide.py`](gen_guide.py) and run
`python gen_guide.py` from this directory. It reads the sail modifier from
`config/millwright.json`, so the page always matches the shipped config. If the server runs a
different modifier, the page's numbers are wrong.

## Install

Put the ZIP (without extracting) in `Mods` on the server and every client, then restart.
Rollback: remove the ZIP and restore the previous `millwright.json`.

## Validation

The patches were applied offline to Millwright 1.3.5's `recipes/grid/windmillrotor.json`:
every patch path resolves, and every resulting recipe has a pattern consistent with its
ingredients, width and height. The patches address recipes by index, so re-check them when
Millwright is updated. The handbook text was checked for
balanced tags, three cells per table row, and item codes that exist in the game and Millwright
assets. Neither the recipes nor the handbook page were tested in the game engine.
