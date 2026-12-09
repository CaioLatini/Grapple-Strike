<p align="center">
  <img src="docs/site/img/og.jpg" alt="Grapple Strike" width="820">
</p>

<p align="center">
  <b>A fast-paced multiplayer FPS built from scratch in Unity 6.</b><br>
  Source-style movement, a momentum-preserving grapple, P2P netcode that runs in the browser and on desktop.
</p>
<p align="center">
  <a href="https://caiolatini.github.io/grapple-strike/">🌎 Website</a>
</p>
<p align="center">
  <a href="https://caiolatini.github.io/grapple-strike/jogar/"><b>▶ Play in the browser</b></a> ·
  <a href="https://github.com/CaioLatini/grapple-strike/releases/latest"><b>⬇ Windows build</b></a>
</p>

<p align="center">
  <img alt="Unity" src="https://img.shields.io/badge/Unity-6000.5-222?logo=unity">
  <img alt="C#" src="https://img.shields.io/badge/C%23-23k%20lines-512BD4?logo=csharp">
  <img alt="Netcode" src="https://img.shields.io/badge/Netcode%20for%20GameObjects-2.13-444">
  <img alt="Platforms" src="https://img.shields.io/badge/platforms-Windows%20%7C%20WebGL-ff7a1a">
</p>

<table>
  <tr>
    <td><img src="docs/site/img/maps/lapso/2.jpg" alt="Lapso Temporal"></td>
    <td><img src="docs/site/img/maps/mesa/1.jpg" alt="Mesa do Gigante"></td>
  </tr>
  <tr>
    <td><img src="docs/site/img/maps/porto/1.jpg" alt="Porto Ferrugem"></td>
    <td><img src="docs/site/img/maps/vilarejo/2.jpg" alt="Vilarejo Muralha"></td>
  </tr>
</table>

## Highlights

**Movement and physics**
- Source-engine style movement ported from CS:GO cvars (Hammer units → meters), simulated in fixed **128-tick** sub-steps: air strafing, auto bunny hop, surfing on steep ramps, weapon-based speed caps and tagging. [`SourceMovement.cs`](Assets/Scripts/Player/SourceMovement.cs)
- Grapple hook with charges that redirects velocity along the rope tangent instead of absorbing it, so momentum carries through swings. Can also hook enemies. [`GrappleHooks.cs`](Assets/Scripts/Player/GrappleHooks.cs)
- Velocity-based fall and impact damage, lean with hitbox offset, ragdoll knockdowns with get-up animations. [`PhysicsRules.cs`](Assets/Scripts/Player/PhysicsRules.cs)
- **Lapso Temporal**: floating islands with per-face gravity fields, walkable upside down, laid out from a seed so every client builds the same map. [`Maps/Lapso`](Assets/Scripts/Maps)

**Networking**
- Host-authoritative P2P on Netcode for GameObjects with three interchangeable transports:
  - **Unity Relay** with join codes, bridging browsers (secure WebSocket) and desktop (UDP) in the same room;
  - a custom **Steam transport** over SteamNetworkingSockets, with lobbies and invites [`SteamTransport.cs`](Assets/Scripts/Net/SteamTransport.cs);
  - a **loopback transport** for offline matches that never opens a port [`LocalTransport.cs`](Assets/Scripts/Net/LocalTransport.cs).
- Client-side **kill replay**: each machine records what it saw at 30 Hz and replays your death through the killer's eyes using ghost copies, without touching the live simulation. [`KillReplay.cs`](Assets/Scripts/Player/KillReplay.cs)

**Gameplay systems**
- Weapons with a CS-like spread model, deterministic learnable spray patterns, damage falloff and wallbang by material thickness. [`WeaponProfile.cs`](Assets/Scripts/Weapons/WeaponProfile.cs)
- Bots that drive the exact same input pipeline as players (`InputFrame`), on a NavMesh baked at runtime from map colliders, with tunable skill profiles. [`Bots/`](Assets/Scripts/Bots)
- Four modes: elimination, deathmatch, team deathmatch and a single-point conquest.

**Content pipeline (almost everything is generated)**
- All 9 maps are written in code (`MapBuilder` + `MapKit` for walls, doors, windows, roofs); an editor bootstrap regenerates scenes, prefabs, materials and map thumbnails. [`ProjectBootstrap.cs`](Assets/Editor/ProjectBootstrap.cs)
- Every sound effect, the intro sting and the lobby minuet are **synthesized at runtime**. No audio files. [`Audio/`](Assets/Scripts/Audio)
- CC0 gun meshes are split into moving parts (bolt, trigger, mag) by detecting disconnected mesh islands, then animated procedurally. [`MeshIslands.cs`](Assets/Editor/MeshIslands.cs), [`WeaponPartsBuilder.cs`](Assets/Editor/WeaponPartsBuilder.cs)
- Weapon skins are drawn as HTML canvas/SVG and rendered to textures through headless Edge. [`ArtSource/Skins`](ArtSource/Skins), [`render-skins.ps1`](Tools/render-skins.ps1)
- Custom toon shading, outlines and sky. [`Assets/Shaders`](Assets/Shaders), [`Resources/Shaders`](Assets/Resources/Shaders)

**Tooling**
- A command-line test harness drives scripted scenarios in the built player (movement, physics, bots, menus, netcode, audio range) and dumps screenshots and frame timings. [`AutoTest.cs`](Assets/Scripts/Net/AutoTest.cs)
- One script publishes the WebGL build to GitHub Pages. [`Tools/`](Tools)

## Project layout

```
Assets/Scripts/
  Player/    movement, grapple, gravity, avatar, camera, kill replay
  Weapons/   weapon data, firing, recoil, viewmodel and animation
  Net/       bootstrap, Relay / Steam / loopback transports, test harness
  Game/      match flow, modes, spawns, spectator
  Bots/      brain, runtime navigation, skill profiles
  Maps/      code-built maps and the Lapso island generator
  Audio/     procedural SFX and music
  UI/        IMGUI menus, lobby, HUD, arsenal, crosshair editor
  Render/    toon post-processing
Assets/Editor/   scene/prefab generation, weapon part splitting, branding
ArtSource/       skin artwork sources
docs/            website and WebGL build (GitHub Pages)
```

## Running it

1. Install **Unity 6000.5.6f1** (add *Web Build Support* for the browser build).
2. Open the project folder in Unity Hub and load `Assets/Scenes/Menu.unity`.
3. Press Play. Builds are under the **GrappleStrike** menu.

Online rooms need the project linked to a Unity Cloud project (Relay). Steam uses the Spacewar test app (480) in development.

More detailed notes, in Portuguese, are in [DEVELOPMENT.md](DEVELOPMENT.md).

## Credits

- Character and gun models: [Quaternius](https://quaternius.com) (CC0).
- [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) (MIT).
- Code, maps, logo, skins, sound and music by Caio Latini.
