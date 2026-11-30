# Slider rendering

g0v0 has a separate rendering path for oversized sliders, including the extreme
coordinates and lengths used in Aspire maps. It preserves selected legacy
behaviours without claiming complete osu!stable compatibility.

## Settings

The osu! ruleset settings include:

| Setting | Default | Effect |
| --- | --- | --- |
| Slider viewport mode (`SliderViewportMode`) | Default | Uses an emulated viewport limit of 32768 pixels on each axis |
| Custom viewport size (`SliderViewportCustomSize`) | `1920x1080` | Sets independent axis limits when Custom mode is selected |
| Use stable-style 2B rendering (`KeepOverlapCirclesVisible`) | Off | Changes visual ordering of overlapping objects; see [classic-2b-input.md](classic-2b-input.md) |
| Show hidden sliders (`ShowHiddenSliders`) | On | Controls visibility of sliders shorter than 1 ms |

These settings do not change hit judgement. The emulated viewport limit is a
compatibility setting; native graphics drivers can have different limits.

## Viewport limit

Ordinary slider bodies retain their existing path renderer. Oversized bodies use
`LegacySliderBodyRenderer`, owned by `PlaySliderBody`, so classic and other skins
share the same geometry handling while retaining their colour profiles.

The oversized renderer prepares original absolute path segments, reduces the
visible range and emits a ridge/cap mesh into a screen-sized framebuffer. Its
projection emulates viewport compression without submitting an enormous viewport
to the driver. Original gameplay path geometry remains separate from this render
data.

Classic bodies use `LegacySliderBodyGradient`. Other skins supply their existing
colour profile. Changes to geometry, visible range, display scale or colour
invalidate cached render data. Pool recycling releases the oversized renderer
so a reused slider can create fresh resources.

## Legacy body scheduling

Imported maps with nonmonotonic legacy end times can depend on stable's active
object search. The original list is ordered by start time, but the search key
uses end time. `LegacySliderBodyDrawState` reproduces that search for body updates.

When a slider leaves the update range, its last generated body remains visible
and snake-in can stop before reaching the full path. A slider which never enters
the range has no visible body. Tick sprites and other nested objects have
independent animation. The decoder preserves raw legacy end times and lengths
as metadata for this calculation, separately from clamped gameplay values.

## Compatibility limits

Extreme paths are sensitive to floating-point precision, display resolution,
viewport limits and graphics backend behaviour. A result at 1920x1080 does not
establish the expected appearance at 1280x720.

Complete-path geometry checks and isolated body captures do not establish full
gameplay compatibility. Frame cadence, seek history, nested sprites, stacking and
scoring must be considered when comparing behaviour with stable.
