# Gnomes Day — alpha progress

Branch `alpha`, backup of everything before the overhaul: tag `backup-pre-alpha-2026-11-29` (commit 94cd349,
also the tip of `rowan-animations`).

Status legend: ✅ done and checked · 🟡 partly done · ⬜ not started.

## Stage 1 — project analysis and backup ✅

### What the project has (keep / reuse)

| Area | Existing | Verdict |
|---|---|---|
| Engine | Unity 6000.0.66f1, **Built-in render pipeline**, PostProcessing v2 | Brief asks for URP → migration planned at the start of stage 3 |
| Player | `RowanTraversal` (CharacterController, PEAK-style grip on any static collider, stamina, mantle, lunge, coyote/jump buffer, fall damage, crouch), `RowanPhysics` (procedural pose + ragdoll tumble/recover), `RowanLook`, `RowanMotion` (clips), `TrailCamera` (first person), `StaminaRing`, `RowanVitals` (health/hunger HUD) | Strong base. Keep, extend (slide, glide, rope, carry/help friends), split into the brief's modules gradually |
| Items | `TrailCargo` (backpack + held item), `ForageItem`, `RowanInteractor` + `IInteractable` (E to use) | Reuse as the start of InventorySystem (4 slots) |
| UI | `GameUI` (UI Toolkit), `TrailFrontEnd` (title/menu, worlds, settings, save checkpoint), `TrailUI` | Reuse; add lobby / join-by-code / difficulty screens |
| Worlds | Blender-built maps: ForestCamp, MushroomValley, MistMarsh, SkyIsle (+ HeartwoodRoute, JuniperTrail test scenes); `MapBuilder`, kit props, puzzles (lever, plate, push block, chest, door) | Keep as content and test beds; the new world is generated |
| World experiments | `WorldGen` (seeded module route), `WorldMap`/`MapDesign` (hand-designed 5-tier Unity Terrain world 1×2 km, bridges network, islands, route bot) | Reuse the pieces: Terrain baking, `SwayBridge`, `ClimbRope`, checkpoints, fall guard, route bot (becomes TraversalValidator) |
| Art | Rowan gnome (Blender), Blender map sources (`GnomesDay_Maps`), model pack (29 clean assets with UVs), CC0 textures (Poly Haven / ambientCG), Magic Forest pack (Blender, Cycles) | Reuse; quality overhaul per the asset brief (one tree first) |
| Rendering bits | Clay / Foliage (wind) / Painted / Surface (triplanar) shaders, light shafts, magic mist, motes, sun shafts, probes, glow lights | Built-in surface shaders → must be rewritten for URP (Shader Graph) |
| Tests | `MapSmoke`, `PuzzleSmoke`, `GDBenchmark` (player-build FPS + screenshots), `WorldSmoke`, `RouteBotTest` | Keep; extend for every stage |

### Gaps against the full brief
Multiplayer (none yet), URP, living acorn + beam, 4-slot inventory with the item list, ropes you can place, glide,
temperature/poison/weather, creatures + AI, day/night with gameplay effects, procedural biomes with chunk loading
and a traversal validator, mist layer (descend / ascend), lobby + join code, difficulty levels, sound, saves of the
expedition, spectator after death.

### Packages checked for Unity 6000.0
- Netcode for GameObjects **2.14.0** (requires 6000.0) + Unity Transport (dependency)
- Multiplayer Services SDK **2.5.0** (sessions = Lobby + Relay, join by code; requires the project to be linked to a Unity Cloud project — a one-time step in the editor by the owner)
- URP 17.0.x is bundled with the editor

## Plan (brief order)

| Stage | Content | Status |
|---|---|---|
| 1 | Analysis, backup point | ✅ |
| 2 | Player controller polish (slide, better ledge grab) + **multiplayer foundation**: NetworkManager, host / join (direct IP now, join code via Relay once the project is linked to Unity Cloud), synced gnomes (position, pose), shared seed | 🟡 next |
| 3 | URP migration + **one big beautiful Mushroom Valley** (700–1000 m, Unity Terrain + meshes, free movement, no fixed routes) | ⬜ |
| 4 | Climbing tuning, 4-slot inventory, ropes, living golden acorn with beam, survival (health, stamina, hunger, temperature, poison) | ⬜ |
| 5 | Playtest pass on the valley (route bot + manual), fun fixes | ⬜ |
| 6 | Procedural generation (seed, domain-warped fractal noise, Voronoi, masks, Poisson vegetation, spline rivers, chunks) + TraversalValidator | ⬜ |
| 7 | Other biomes, creatures, weather, co-op actions (pull up, catch, revive) | ⬜ |
| 8 | Full expedition: camp → surface → below the mist → up above it → Great Oak | ⬜ |
| 9 | Art, animation, UI, audio, performance | ⬜ |
| 10 | Test and playable build | ⬜ |

## Honest scope note
The brief describes months of team work. Each stage ends in a working, committed state with real screenshots and
measured FPS; whatever does not fit stays listed here as the next tasks.
