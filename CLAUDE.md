# Gnomes Day

Unity project root. Open this folder in Unity Hub using Unity `6000.0.66f1`.

## Project focus

Build a premium stylized cozy-fantasy game with an organic clay-like gnome, expressive first-person traversal, soft lighting, and a handcrafted forest. The visual bar is inspired by the game-feel of PEAK, while all models, materials, code, shaders, animation, and scenes must remain original.

## Current entry points

- `Assets/Scenes/HeartwoodRoute.unity` is the current vertical-slice scene.
- `Assets/Scenes/JuniperTrail.unity` is the traversal and interaction test scene.
- `Assets/Characters/Rowan.fbx` is the runtime gnome model.
- `Assets/Editor/TrailBuilder.cs` and its partial files generate the test worlds.
- `Assets/Scripts/RowanTraversal.cs`, `RowanPhysics.cs`, `RowanLook.cs`, and `TrailCamera.cs` own movement, procedural pose, ragdoll response, gaze, and first-person camera.

## Working rules

1. Inspect existing systems before editing. The working tree may contain user changes.
2. Preserve both scenes and validate changes in Unity Play Mode.
3. Use mesh-based assets with organic silhouettes. Do not use visible cubes, spheres, cylinders, or capsules as final artwork.
4. Keep the active renderer compatible with the current Built-in Render Pipeline unless a deliberate, complete pipeline migration is proposed and approved.
5. Prefer original procedural meshes, Blender-authored assets, textures, shaders, and materials. Do not copy assets from PEAK or other commercial games.
6. Do not overwrite `.blend`, `.fbx`, scene, material, or source files unless the requested change requires it. Create a backup or a new asset version for major art rewrites.
7. Run a focused Unity smoke test after changes. Report real console errors and observed results.

## Existing controls

- WASD moves, Shift sprints, Space jumps, E grabs or climbs, Tab opens the backpack, F stores or retrieves an item, N changes time of day, Esc opens pause.

## Immediate quality targets

- Character must feel weighted and alive through controlled secondary motion, grounded steps, hand/foot placement, and bounded ragdoll recovery.
- Scene should use authored terrain contours, rock meshes, trunks, foliage layers, material variation, fog, color grading, and warm/cool lighting.
- Preserve playability and performance on an RTX 3050 at 1080p.
