# Blender map generators (Gnomes Day)

Python run inside Blender 5.3 (`blender -b <map>.blend --python <step>.py`, with these folders on `sys.path`).
`h.py` holds the shared helpers; every folder is one map version.

- `SkyIsle_v02/`: floating islands (`isle2.py`, `rocks.py`, `tree.py`, `props.py`, `scatter.py`), steps `s00`…`s09`.
- `ForestCamp_v01/`: forest kit (`forest.py` pines and terraces, `campkit.py` camp props, `flora.py`).
- `MistMarsh_v01/`: marsh kit (`marsh.py`), day/night (`tod.py`), route-first terrain (`route.py`).
- `ForestCamp_v02/`: the big ForestCamp map (`fv2_build.py`, config `fcfg.py`, mountain ring `fv2_backdrop.py`).

Export for Unity: run `export_prep.py` on the map (it saves `<map>_export.blend` with kits unlinked, game LODs and
`_nocol` tags), then `../export_map.py -- <Scene> <Name> Assets/Maps/<Name>`.
The .blend sources live outside the repo in `Downloads/GnomesDay_Maps/`.
- `MistMarsh_v02/`: big marsh (`mv2_build.py`, config `mcfg.py`): boardwalk over ponds, ruins, chasm bridge; `fix_abutment*.py` flush the bridge heads.
- `SkyIsle_v03/`: island chain (`sv3_build.py`), `clear_route.py` keeps the walk line clear of trees.

Route check: `route.walk_check(R)` walks the gnome capsule (radius 0.29, step 0.255) along the route and reports steps and blockers.
