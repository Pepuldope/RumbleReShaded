## v1.2.0-dev.4
RUMBLE 0.6 fixes:
- **Legacy Cam is shaded again** - 0.6 moved the legacy recording camera to a render texture, and the mod skips those, since every other one is a preview. The window and recordings drew unshaded, and in VR that camera's canvas sits over the headset view, so it looked as though shaders had stopped altogether.
- **The live link can no longer freeze the game** - a client sending faster than a frame could apply, or one that stopped reading what it was sent, could hold the main thread. Messages are now applied a bounded number per frame and replies written off it. Nothing a client sends is lost: a look or a global replaces the last for its pack.
- **A malformed look no longer throws** - a look whose pack was JSON `null` threw out of `OnUpdate`, and MelonLoader logged it each time one arrived. Guarded, the way `release` already was (spotted in review).
- **Builds against 0.6's XR module** - `UnityEngine.VRModule` became `UnityEngine.XRModule`.
- **Debug logging explains every camera** - that line used to be left out whenever a headset was active, which was the one case that needed it, and switching Debug logging on mid-session never produced it. Both fixed.

## v1.2.0-dev.3
- **Flatscreen** - packs now draw with no headset active (no OpenXR runtime, say), on any base game camera drawing to the screen. In VR nothing changes.
- **Quieter log** - the diagnostic lines this mod wrote during play are off by default now (a structure hit logged twice a second on its own). A new **Debug logging** setting turns them back on - turn it on before reporting a problem. Warnings and errors are unaffected.
- **Each eye's position and lens, as shader globals** - `_RRS_eyes`, `_RRS_eyeToWorld0`/`1` and `_RRS_eyeInvProjection0`/`1`, so a pack can build a ray through a pixel from where the eye really is. Without them a pack drawing in the air showed it on the surfaces behind instead in VR, as if both eyes shared one position. See `ShaderCreation/AUTHORING_GUIDE.md`.
- **Live link** (off by default) - lets a tool on this PC preview looks in the running game, through `RRS.Override`, and set shader globals as a mod does during play (a beat, a clock), which go back to 0 when it leaves. A new setting turns it on; it listens on this PC only, and your settings are never changed. See `docs/LIVE_LINK.md`.
- **Removed unreachable dev scaffolding** - the mask sandwich ladder, the RenderGraph mask route (hard-disabled since it crashed a PC), the category tagger and recolour, the scene survey and the solid-fill probe: ~2,900 lines no shipped build could reach, because every entry point was parked and every switch pinned off. No behaviour change, and it clears both compiler warnings. All of it is in the git history if it is ever wanted back.

## v1.2.0-dev.2
For mods that drive packs (additive API, `ApiVersion` unchanged):
- **`RRS.Override(modId, pack)`** - take temporary control of a pack's on/off and sliders without touching the player's settings. Returns a `PackOverride`: set `Enabled`, `Set(parameter, value)` by label or shader property, blend with `Weight` (0..1, so a fade is just animating it), and `Dispose()` to hand the pack back. Nothing is saved, so the menu keeps showing the player's own choices and a crash can't leave someone else's look in their config. Overrides from several mods stack in creation order.
- **`RRS.Packs`** - a snapshot of installed packs: id, name, author, and each parameter's range and default, with both the player's value and the value in use once overrides are blended in.
- **`RRS.Preload(pack)`** - load a pack's bundle now (during a countdown or loading screen) instead of hitching the first frame it's switched on.
- **`RRS.Enabled`** - the player's master switch.
- **Fix: a pack loaded before it was first drawn could fail for the whole session** ("Unity refused the bundle"). Unity freed the unused material, and reloading the still-loaded bundle file was refused. The material is now kept from being freed, and if it is lost anyway it is taken from the loaded bundle again.
- **`RRS.SetGlobal` names are now readable from shaders**: `"mymod.charge"` is published as `_RRS_mymod_charge` (a `.` can't appear in a shader property name). The dotted name is still set too.

## v1.2.0-dev.1
- **A failure in the render pass no longer takes the game down.** If the pass throws, the mod reports it once, switches its effects off and lets the game carry on — previously an exception inside URP's render-graph recording killed the process, and because packs default to on it could do so before you ever reached the menu.
- **It retries by itself.** After a failure the pass tries again on the next scene load, up to three times, then stays off until you restart. A one-off glitch heals with nothing to do; a real fault stops after three log entries instead of spamming.
- Each attempt logs the camera target it saw (`[diag] RRSRenderPass: activeColor …`), which is the line to include if you report a problem.
- **Packs now live in `UserData/RumbleReShaded/`** (one folder per pack) instead of loose at the top of `UserData/` — the mod has its own folder you drop packs into, like AdditionalSounds. Move your existing pack folders into `UserData/RumbleReShaded/`.
- Menu trimmed to what a player needs: **Enabled** and **Reload packs**, plus each pack's own section. The render-graph debug entries were development instruments and are gone.


## v1.1.0
- Switched the settings UI from ModUI to **UIFramework** (the current standard; ModUI is deprecated). Dependency changed accordingly.
- Each pack now gets its own collapsible section with an on/off toggle and a real min/max slider per parameter; **Reload packs** is now a proper button.
- Slider changes apply **live** while you drag (no save step). Settings now persist via MelonPreferences.

## v1.0.0
- Initial release.
- Loads community shader packs from `UserData/` and applies them as full-screen VR post-processing (runs after transparents, so it covers particles, trails and world UI in both eyes).
- Per-pack on/off toggle and live parameter sliders in ModUI.
- Ships two example packs: **Grayscale** and **UltraShade** (full cinematic stack — ACES tonemap, exposure, white balance, saturation/contrast, bloom, sharpening, chromatic aberration, film grain, vignette, depth fog).
- Includes pack-authoring guides in `ShaderCreation/` for making your own looks.
