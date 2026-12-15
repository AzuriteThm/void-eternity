# Native gameplay filters

The production player now separates original room FX (world depth order), proxy
composition, and original stage final shaders (Draw GUI Begin). Custom Songs Mod
keeps the supplied IC path; MARENOL keeps its independently checked dedicated path.

| Original objects | Final shader route |
| --- | --- |
| Unraveling, Distorted Fate, Astellion, Sekaisen | `shader_unraveling_main` |
| Aleph, Extendnova, Plaudite | `shader_supernova_main` |
| RAM | `shader_ram_main` |
| ___ | `shader___main` |
| Times | `shader_times_main` |
| Pictured | `c_shader`: Times / Unraveling |
| Angelstar, Scarlet Death | `shadermode` 0 / 1 / 2: Unraveling / Supernova / RAM |
| Dracula | original JPEG pass, then glitch pass |

Room definitions retain the original depth, visibility, effect properties and
sampler art. Connected controls include old film, chroma/underwater, colourise,
hue, colour balance, edge detection, posterise, twirl, zoom blur, jacket contrast,
large blur, and the existing optimized glow pass. Background effects are drawn
between actual renderer depth bands; they do not blur the notes or foreground HUD.

Last Wish uses its own `film`, `filmsat`, `lwflickerspd`, `lwjitterintensity`,
`lwchroma`, and `glow` controls. `o_lastwish_cover` runs above film, following
`lwcover`. Explicit UI alpha tracks are honored. DF countdown has an independent
combo alpha when `fade_in_track` is false, matching `o_combodisplay`; it remains
visible when ordinary UI fades out and overrides the ordinary top-number option.

The same alpha rule now covers the ordinary Combo / score / accuracy number
before and after the countdown. It is no longer conditional on `df_countdown>0`.
The fixed-GUI hit graph also draws alongside that number, as the world-HUD path
already did. A chart having a `uialpha` track does not by itself enable fading
for the Combo and judgement objects; their source `fade_in_track` flag decides.
Native top numbers also persist independently of the short-lived last-judgement
cache, including after the countdown ends. Explicit `hide_combo` and the ordinary
top-number option still control visibility. Graph mode suppresses fallback judge
text while rendering the original graph and hit markers.

The source expression `cc.mod_uialpha = 1 - cc.mod_cover1` is now imported as
stage metadata, including when it lives inside a native shader callback. RAM,
MARENOL and ___ execute that assignment before sampling the frame. A cover-driven
UI does not need an explicit `uialpha` VSM track. It fades the ordinary HUD
(pause, score, tally, credits, difficulty) independently of the Combo group;
otherwise those texts incorrectly survive and get clipped by the proxy crops.

`Tools/import_native_filters.py` retains the 21 original GLSL / compiled DXBC
programs and produces the HLSL and room metadata. GLSL constants become HLSL
`static const`; otherwise Unity can treat the Bloom sampling step as an unbound
material value. The JPEG block-boundary 0/0 is defined as the block start, avoiding
black columns. Native final shaders render at the actual presentation size.

Validation: `Tools/check_native_filters.py` executes original DXBC offscreen with
the same input, sampler textures and uniforms. Unity request
`native-filter-shaders` compiles all 28 programs and compares 63 resulting frames,
including the seven original OLDTV passes used by Self and Stop-motion.
The average RGB-error limit is 1/255. The noisy barrel family permits up to 2%
of channels beyond 4/255 due to shader-model hash and point-sampling rounding;
other filters permit 1%. This is not a claim of bit-identical random samples.
`whole-ic` additionally captures real charts at filter trigger times and checks
the actual applied passes, countdown state, AP timing, pause backdrop and save.

The completed run passed all 49 image comparisons and all six Angelstar / Scarlet
Death mode routes at 1920×1080. The complete-player regression passed 46 real
chart captures, including Last Wish at 146.5 / 162.01 / 210.1 seconds, Scarlet
Death posterise, Extendnova edge, and DF's white-background countdown at 128
seconds (`21.60`, ordinary UI alpha 0, countdown alpha 1). The player profile was
compared byte for byte and remained unchanged. The Scarlet Death quest state
used by this regression belongs only to its isolated fixture profile.
The added DF captures verify actual screen pixels for the ordinary `1010000`
minus-score display and `100.00` accuracy display while UI alpha is zero, along
with the countdown and the persistent number after the last judgement expires.
The ___ captures additionally verify UI alpha 1 / partial fade / 0 and Combo
alpha 1. After the cover fade the actual world HUD contains only the AP badge;
pause, score, credits, difficulty and judgement tally are no longer submitted.

This inventory covers the active gameplay filter routes found in the supplied
object draw events and room FX. Story coroutines, movie/background objects and
unused uniform declarations are separate: binding a uniform in Create without
an original draw call is not treated as evidence of a final-screen filter.
The numerical comparisons cover the shader equations, rather than certifying
every story scene or every frame of an animation as pixel-identical.

The OLDTV comparisons preserve the source convolution array layout, linear input
sampling, and all noise/static/dirt sampler bindings. Their original order is
Noise, Composite (twice for Self), Bleeding, Television, Chromatic, Scanline
(Stop-motion), Tube. The original timer adds zero, so its noise offset and
convolution kernel are fixed. All 14 added DXBC comparisons pass. Native room
backgrounds with embedded effects are rendered in isolated layer surfaces;
they do not apply underwater/heat haze to the foreground notes.

Entry context controls execution. A chart containing a VSM is not sufficient to
activate it during ordinary play. `NativeEntryPolicy` preserves the original
cc exclusions and keeps story dialogue / story-room OLDTV separate from normal
song selection. `Validation` is an explicit scene-review context, not a saved
player setting. The Node Flowchart / Betweenspace entry types are passed to the
adapter by the caller; this change does not create those game-mode menus.

Timed song dialogue follows `c_play` / `c_playm` cue times. Confirm/space do not
choose a page, pause the song or change cue time. TextDrawer's 10 ms character
interval, inline colours/effects, word wrap, dynamic textbox Y and bottom
overlay depth are reproduced. The textbox covers its screen region; the adapter
does not disable note judgement or hide every lane while it is visible.

See [the VSM inventory](NATIVE_VSM_COVERAGE.md) for scene objects and callbacks
that sit outside the final-filter route.
